using FluentValidation;
using Hdy.Service.Common;
using Hdy.Service.Policies;
using Microsoft.Extensions.Logging;

namespace Hdy.Service.Messages;

/// <summary>
/// Gửi tin (REST hoặc Hub). Gửi lại cùng ClientMsgId trả về tin đã có — không tạo trùng.
/// <paramref name="ReplyToMessageId"/>: trả lời một tin CÙNG hội thoại (khác hội thoại → 400 reply_not_found).
/// </summary>
public sealed record SendMessageCommand(Guid ConversationId, Guid ClientMsgId, MessageType TypeId, string? Content, string? Payload, long? ReplyToMessageId = null);

public sealed class SendMessageValidator : AbstractValidator<SendMessageCommand>
{
    public SendMessageValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
        RuleFor(x => x.ClientMsgId).NotEmpty();
        RuleFor(x => x.TypeId).IsInEnum().NotEqual(MessageType.System);
        RuleFor(x => x.Content).MaximumLength(Message.MaxContentLength);
        RuleFor(x => x.Content).NotEmpty().When(x => x.TypeId == MessageType.Text).WithMessage("Nội dung tin trống.");
        RuleFor(x => x.Content).Empty().When(x => x.TypeId == MessageType.Call).WithMessage("Tin cuộc gọi không có nội dung.");
        RuleFor(x => x.Payload).MaximumLength(PayloadNormalizer.MaxPayloadLength);
        RuleFor(x => x.Payload).NotEmpty().When(x => x.TypeId != MessageType.Text).WithMessage("Thiếu Payload.");
        RuleFor(x => x.ReplyToMessageId).GreaterThan(0).When(x => x.ReplyToMessageId is not null);
    }
}

public sealed partial class MessageService
{
    public async Task<Result<SendMessageResult>> SendAsync(Actor actor, SendMessageCommand command, CancellationToken ct)
    {
        var validation = await sendValidator.ValidateAsync(command, ct);
        if (!validation.IsValid)
        {
            return Error.Validation("validation", validation.Errors[0].ErrorMessage);
        }

        var conversation = await conversations.GetByIdAsync(command.ConversationId, ct);
        if (conversation is null || !ChatPolicy.CanRead(actor, conversation))
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        var sender = await participants.FindByIdAsync(actor.ParticipantId, ct);
        if (sender is null)
        {
            return Error.NotFound();
        }

        if (!ChatPolicy.CanSend(actor, conversation))
        {
            return Error.Forbidden("policy_denied", "Bạn chỉ có quyền xem cuộc trò chuyện này.");
        }

        // Gửi lại: trả về tin đã có (idempotent). Kiểm tra SAU CanRead/CanSend để không lộ tin của hội thoại khác.
        var duplicate = await messages.FindByClientIdAsync(command.ConversationId, command.ClientMsgId, ct);
        if (duplicate is not null)
        {
            return new SendMessageResult(duplicate.Id, duplicate.ClientMsgId, duplicate.CreatedDate, Duplicate: true);
        }

        if (ChatPolicy.CheckSend(actor, sender, conversation) is { } denied)
        {
            return denied;
        }

        // Trả lời: tin gốc phải thuộc CHÍNH hội thoại này (không cho trích dẫn tin của hội thoại khác → lộ nội dung).
        if (command.ReplyToMessageId is { } replyId)
        {
            var original = await messages.FindByIdAsync(replyId, ct);
            if (original is null || original.ConversationId != conversation.Id)
            {
                return Error.Validation("reply_not_found", "Không tìm thấy tin nhắn được trả lời.");
            }
        }

        if (conversation.TypeId == ConversationType.Direct && conversation.IsMember(sender.Id))
        {
            var other = conversation.Members.First(m => m.ParticipantId != sender.Id).ParticipantId;
            if (await moderation.IsBlockedEitherWayAsync(sender.Id, other, ct))
            {
                return Error.Forbidden(DomainErrors.Blocked, "Không thể gửi tin: một trong hai người đã chặn người kia.");
            }
        }

        var normalized = await payloads.NormalizeAsync(actor, conversation.Id, command.TypeId, command.Payload, ct);
        if (!normalized.IsSuccess)
        {
            return normalized.Error!;
        }

        var payload = normalized.Value!.Payload;
        // D-052: tin cuộc gọi — server tự đặt nội dung "Cuộc gọi nhỡ từ <tên người bấm gọi>" (client không gửi chữ).
        var content = command.TypeId == MessageType.Call ? Message.MissedCallText(actor.DisplayName) : command.Content;
        var attachmentId = normalized.Value.Attachment?.Id;
        SendOutcome outcome;
        try
        {
            // Execution strategy có thể chạy lại lambda (lỗi tạm thời) → lambda tự tải lại aggregate và kiểm tra lại policy,
            // không dùng entity đã sửa ở lần chạy trước.
            outcome = await unitOfWork.ExecuteInTransactionAsync(
                async token =>
                {
                    unitOfWork.ClearTracking();
                    var conv = await conversations.GetByIdAsync(command.ConversationId, token);
                    var me = await participants.FindByIdAsync(actor.ParticipantId, token);
                    if (conv is null || me is null)
                    {
                        return new SendOutcome(null, Error.NotFound("Không tìm thấy cuộc trò chuyện."), null, false);
                    }

                    if (ChatPolicy.CheckSend(actor, me, conv) is { } recheck)
                    {
                        return new SendOutcome(null, recheck, conv, false);
                    }

                    var joined = false;

                    // Support: admin trả lời được thêm làm thành viên. Direct của chung đội admin: KHÔNG thêm.
                    // D-048: chưa ai nhận → người trả lời đầu tiên nhận; đã có người xử lý → giữ nguyên (nhận thay bằng nút "Nhận xử lý").
                    if (actor.IsAdmin && conv.TypeId == ConversationType.Support)
                    {
                        if (!conv.IsMember(me.Id))
                        {
                            conv.EnsureMember(me.Id, clock.UtcNow);
                            joined = true;
                        }

                        if (conv.AssignedAdminParticipantId is null)
                        {
                            conv.AssignTo(me.Id);
                        }
                    }

                    // 1. INSERT Messages  2. UPDATE Conversations (LastMessage*)  3. UPDATE Members (UnreadCount += 1)
                    var created = Message.Create(conv.Id, me.Id, command.ClientMsgId, command.TypeId, content, payload, clock.UtcNow, command.ReplyToMessageId);
                    var flag = moderator.Evaluate(created.Content);
                    if (flag is not null)
                    {
                        created.Flag(flag);
                    }

                    conv.AddMessage(created, me);
                    messages.Add(created);
                    await unitOfWork.SaveChangesAsync(token);

                    conv.OnMessagePersisted(created);
                    if (attachmentId is { } aid)
                    {
                        var attachment = await attachments.FindByIdAsync(aid, token)
                            ?? throw new DomainException(DomainErrors.NotFound, "Tệp đính kèm không còn tồn tại.");
                        attachment.AttachTo(created, me.Id);
                    }

                    await unitOfWork.SaveChangesAsync(token);
                    return new SendOutcome(created, null, conv, joined);
                },
                ct);
        }
        catch (UniqueConstraintViolationException)
        {
            // Hai request cùng ClientMsgId chạy song song: bên thua lấy tin của bên thắng.
            unitOfWork.ClearTracking();
            var existing = await messages.FindByClientIdAsync(command.ConversationId, command.ClientMsgId, ct);
            if (existing is null)
            {
                throw;
            }

            return new SendMessageResult(existing.Id, existing.ClientMsgId, existing.CreatedDate, Duplicate: true);
        }
        catch (DomainException ex)
        {
            unitOfWork.ClearTracking();
            return Error.Forbidden(ex.Code, ex.Message);
        }

        if (outcome.Error is not null)
        {
            unitOfWork.ClearTracking();
            return outcome.Error;
        }

        var message = outcome.Message!;
        // 4. Đã commit → 5. phát realtime → 6. enqueue push cho người offline.
        await PublishAsync(outcome.Conversation!, message, outcome.JoinedNow, ct);
        return new SendMessageResult(message.Id, message.ClientMsgId, message.CreatedDate, Duplicate: false);
    }

    private async Task PublishAsync(Conversation conversation, Message message, bool joinedNow, CancellationToken ct)
    {
        var memberIds = conversation.Members.Select(m => m.ParticipantId).ToList();
        try
        {
            if (joinedNow)
            {
                await notifier.JoinConversationAsync(conversation.Id, memberIds, ct);
            }

            var dto = await messages.GetDtoAsync(message.Id, includeModeration: false, ct);
            if (dto is not null)
            {
                await notifier.MessageCreatedAsync(dto, ct);
            }

            await notifier.ConversationUpdatedAsync(conversation.Id, memberIds, ct);

            // H-03: hộp thư chung của đội admin (Support, Direct do admin mở) → báo mọi admin online.
            if (conversation.TypeId == ConversationType.Support || conversation.IsAdminShared)
            {
                await notifier.AdminInboxUpdatedAsync(conversation.Id, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Tin đã lưu; client sẽ nhận qua /sync khi kết nối lại.
            LogRealtimeFailed(logger, ex, message.Id);
        }

        try
        {
            jobs.EnqueueMessagePush(message.Id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // L-02: tin đã commit → không trả lỗi cho client vì hàng đợi push tạm lỗi.
            LogPushEnqueueFailed(logger, ex, message.Id);
        }
    }

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning, Message = "Không enqueue được push cho message {MessageId}")]
    private static partial void LogPushEnqueueFailed(ILogger logger, Exception ex, long messageId);

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "Phát realtime thất bại cho message {MessageId}")]
    private static partial void LogRealtimeFailed(ILogger logger, Exception ex, long messageId);
}

/// <summary>Kết quả của lambda trong transaction (có thể chạy lại khi retry).</summary>
internal sealed record SendOutcome(Message? Message, Error? Error, Conversation? Conversation, bool JoinedNow);
