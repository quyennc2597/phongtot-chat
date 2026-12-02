using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin;

/// <summary>
/// (Admin) Đánh dấu hội thoại đã xử lý xong (Resolved) hoặc mở lại. Người dùng nhắn tiếp thì hội thoại tự mở lại.
/// <paramref name="Unflag"/> = true: bỏ cờ "Bị gắn cờ" sau khi đã xem xét.
/// </summary>
public sealed record ResolveConversationCommand(Guid ConversationId, bool Resolved = true, bool Unflag = false);

public sealed partial class AdminService
{
    public async Task<Result<ConversationStateDto>> ResolveConversationAsync(Actor actor, ResolveConversationCommand command, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        var conversation = command.ConversationId == Guid.Empty ? null : await conversations.GetByIdAsync(command.ConversationId, ct);
        if (conversation is null)
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        if (conversation.StatusId == ConversationStatus.Locked)
        {
            return Error.Conflict(DomainErrors.ConversationLocked, "Hãy mở khóa trước khi đổi trạng thái.");
        }

        if (command.Resolved)
        {
            conversation.Resolve();
        }
        else
        {
            conversation.Reopen();
        }

        if (command.Unflag)
        {
            conversation.Unflag();
        }

        audit.Record(
            actor,
            command.Resolved ? AdminActions.ResolveConversation : AdminActions.ReopenConversation,
            AuditTargets.Conversation,
            conversation.Id.ToString("D"),
            new { unflag = command.Unflag });
        await unitOfWork.SaveChangesAsync(ct);
        return await ConversationStatePublisher.PublishAsync(conversation, notifier, ct);
    }
}
