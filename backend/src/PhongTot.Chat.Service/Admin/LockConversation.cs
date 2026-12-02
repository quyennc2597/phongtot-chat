using FluentValidation;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin;

/// <summary>(Admin) Khóa / mở khóa hội thoại. Hội thoại bị khóa không gửi được tin (trừ tin hệ thống).</summary>
public sealed record LockConversationCommand(Guid ConversationId, bool Locked, string? Reason);

public sealed class LockConversationValidator : AbstractValidator<LockConversationCommand>
{
    public LockConversationValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed record ConversationStateDto(Guid ConversationId, ConversationStatus StatusId, long? AssignedAdminParticipantId);

public sealed partial class AdminService
{
    public async Task<Result<ConversationStateDto>> LockConversationAsync(Actor actor, LockConversationCommand command, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        if (await lockValidator.CheckAsync(command, ct) is { } invalid)
        {
            return invalid;
        }

        var conversation = await conversations.GetByIdAsync(command.ConversationId, ct);
        if (conversation is null)
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        if (command.Locked)
        {
            conversation.Lock();
        }
        else
        {
            conversation.Reopen();
        }

        audit.Record(
            actor,
            command.Locked ? AdminActions.LockConversation : AdminActions.UnlockConversation,
            AuditTargets.Conversation,
            conversation.Id.ToString("D"),
            new { reason = command.Reason });
        await unitOfWork.SaveChangesAsync(ct);
        return await ConversationStatePublisher.PublishAsync(conversation, notifier, ct);
    }
}

/// <summary>Phát "conversationUpdated" cho mọi thành viên sau khi đổi trạng thái hội thoại.</summary>
internal static class ConversationStatePublisher
{
    public static async Task<ConversationStateDto> PublishAsync(Conversation conversation, IRealtimeNotifier notifier, CancellationToken ct)
    {
        await notifier.ConversationUpdatedAsync(conversation.Id, conversation.Members.Select(m => m.ParticipantId).ToList(), ct);
        return new ConversationStateDto(conversation.Id, conversation.StatusId, conversation.AssignedAdminParticipantId);
    }
}
