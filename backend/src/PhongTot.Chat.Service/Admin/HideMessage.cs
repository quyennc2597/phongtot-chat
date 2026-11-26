using FluentValidation;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin;

/// <summary>(Admin) Ẩn tin vi phạm. Người dùng thấy "Tin nhắn đã bị ẩn"; admin vẫn xem được nội dung.</summary>
public sealed record HideMessageCommand(long MessageId, string? Reason);

public sealed class HideMessageValidator : AbstractValidator<HideMessageCommand>
{
    public HideMessageValidator()
    {
        RuleFor(x => x.MessageId).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed partial class AdminService
{
    public async Task<Result<Unit>> HideMessageAsync(Actor actor, HideMessageCommand command, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        if (await hideValidator.CheckAsync(command, ct) is { } invalid)
        {
            return invalid;
        }

        var message = await messages.FindByIdAsync(command.MessageId, ct);
        var admin = await participants.FindByIdAsync(actor.ParticipantId, ct);
        if (message is null || admin is null)
        {
            return Error.NotFound("Không tìm thấy tin nhắn.");
        }

        try
        {
            message.Hide(admin, clock.UtcNow);
        }
        catch (DomainException ex)
        {
            return Error.Conflict(ex.Code, ex.Message);
        }

        // #19: tin cuối bị ẩn → xem trước "Tin nhắn đã bị ẩn".
        var conversation = await conversations.GetByIdAsync(message.ConversationId, ct);
        conversation?.OnMessageHidden(message);

        audit.Record(actor, AdminActions.HideMessage, AuditTargets.Message, message.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), new
        {
            conversationId = message.ConversationId,
            reason = command.Reason,
            flagReason = message.FlagReason,
        });
        await unitOfWork.SaveChangesAsync(ct);

        await ModerationPublisher.PublishMessageUpdatedAsync(messages, notifier, message.Id, ct);
        if (conversation is not null)
        {
            await notifier.ConversationUpdatedAsync(conversation.Id, conversation.Members.Select(m => m.ParticipantId).ToList(), ct);
        }

        return Unit.Value;
    }
}

/// <summary>Phát "messageUpdated" (đã che nội dung) sau khi commit.</summary>
internal static class ModerationPublisher
{
    public static async Task PublishMessageUpdatedAsync(IMessageRepository messages, IRealtimeNotifier notifier, long messageId, CancellationToken ct)
    {
        var dto = await messages.GetDtoAsync(messageId, includeModeration: false, ct);
        if (dto is not null)
        {
            await notifier.MessageUpdatedAsync(dto.Redact(includeModeration: false), ct);
        }
    }
}
