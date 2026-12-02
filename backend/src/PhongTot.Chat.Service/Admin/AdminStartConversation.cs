using FluentValidation;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Messages;
using PhongTot.Chat.Service.Participants;

namespace PhongTot.Chat.Service.Admin;

/// <summary>
/// (Admin – "Nhắn tin mới") Mở hội thoại 1-1 với bất kỳ Khách / Môi giới / Chủ nhà, kèm ngữ cảnh phòng (tuỳ chọn)
/// và tin đầu tiên (tuỳ chọn). Đã có hội thoại cùng cặp + ngữ cảnh thì dùng lại (PairKey).
/// </summary>
public sealed record AdminStartConversationCommand(
    long? TargetParticipantId,
    string? TargetUserId,
    AppType? TargetAppTypeId,
    ContextType ContextTypeId,
    string? ContextId,
    string? FirstMessage,
    Guid? ClientMsgId);

/// <param name="Created">true → hội thoại mới (Api trả 201 Created), false → dùng lại hội thoại cũ (200).</param>
/// <param name="FirstMessageError">Mã lỗi khi gửi tin đầu thất bại (hội thoại vẫn được trả để mở).</param>
public sealed record AdminStartConversationResult(ConversationListItemDto Conversation, bool Created, SendMessageResult? FirstMessage, string? FirstMessageError = null);

public sealed class AdminStartConversationValidator : AbstractValidator<AdminStartConversationCommand>
{
    public AdminStartConversationValidator()
    {
        RuleFor(x => x.ContextTypeId).IsInEnum();
        RuleFor(x => x.ContextId).MaximumLength(64);
        RuleFor(x => x.ContextId).NotEmpty().When(x => x.ContextTypeId != ContextType.None);
        RuleFor(x => x.TargetUserId).MaximumLength(64);
        RuleFor(x => x.TargetAppTypeId).Must(t => t is null or AppType.Customer or AppType.Broker or AppType.Host)
            .WithMessage("Chỉ nhắn được Khách thuê, Môi giới hoặc Chủ nhà.");
        RuleFor(x => x)
            .Must(x => x.TargetParticipantId is > 0 || (!string.IsNullOrWhiteSpace(x.TargetUserId) && x.TargetAppTypeId is not null))
            .WithMessage("Cần chỉ định người nhận.");
        RuleFor(x => x.FirstMessage).MaximumLength(Message.MaxContentLength);
    }
}

public sealed partial class AdminService
{
    public async Task<Result<AdminStartConversationResult>> StartConversationAsync(Actor actor, AdminStartConversationCommand command, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        if (await startValidator.CheckAsync(command, ct) is { } invalid)
        {
            return invalid;
        }

        var admin = await participants.FindByIdAsync(actor.ParticipantId, ct);
        if (admin is null)
        {
            return Error.NotFound();
        }

        var target = await resolver.ResolveAsync(new ParticipantRef(command.TargetParticipantId, command.TargetUserId, command.TargetAppTypeId), ct);
        if (!target.IsSuccess)
        {
            return target.Error!;
        }

        if (target.Value!.IsAdmin)
        {
            return Error.Validation("invalid_target_role", "Không mở hội thoại 1-1 giữa hai quản trị viên.");
        }

        var startedAt = clock.UtcNow;
        var opened = await opener.OpenDirectAsync(admin, target.Value, command.ContextTypeId, command.ContextId, ct);
        if (!opened.IsSuccess)
        {
            return opened.Error!;
        }

        var conversation = opened.Value!;
        var created = conversation.CreatedDate >= startedAt;
        audit.Record(actor, AdminActions.StartConversation, AuditTargets.Conversation, conversation.Id.ToString("D"), new
        {
            targetParticipantId = target.Value.Id,
            targetAppType = target.Value.AppTypeId,
            contextType = command.ContextTypeId,
            contextId = command.ContextId,
            created,
        });
        await unitOfWork.SaveChangesAsync(ct);

        SendMessageResult? first = null;
        string? firstError = null;
        if (!string.IsNullOrWhiteSpace(command.FirstMessage))
        {
            var sent = await messageService.SendAsync(
                actor,
                new SendMessageCommand(conversation.Id, command.ClientMsgId ?? Guid.NewGuid(), MessageType.Text, command.FirstMessage, null),
                ct);

            // L-03: tin đầu lỗi (vd. hội thoại cũ đang khóa) vẫn trả hội thoại để admin mở, kèm mã lỗi.
            first = sent.IsSuccess ? sent.Value : null;
            firstError = sent.IsSuccess ? null : sent.Error!.Code;
        }

        var dto = await conversations.GetItemAsync(conversation.Id, actor.ParticipantId, viewerIsAdmin: true, ct);
        return dto is null ? Error.NotFound() : new AdminStartConversationResult(dto, created, first, firstError);
    }
}
