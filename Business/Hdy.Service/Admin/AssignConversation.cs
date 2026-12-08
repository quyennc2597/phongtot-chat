using Hdy.Service.Common;

namespace Hdy.Service.Admin;

/// <summary>(Admin) Giao hội thoại hỗ trợ cho một admin. <c>AdminParticipantId = null</c> → nhận về mình.</summary>
public sealed record AssignConversationCommand(Guid ConversationId, long? AdminParticipantId);

public sealed partial class AdminService
{
    public async Task<Result<ConversationStateDto>> AssignConversationAsync(Actor actor, AssignConversationCommand command, CancellationToken ct)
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

        if (conversation.TypeId != ConversationType.Support)
        {
            return Error.Validation("not_support_conversation", "Chỉ giao được hội thoại hỗ trợ.");
        }

        var assigneeId = command.AdminParticipantId ?? actor.ParticipantId;
        var assignee = await participants.FindByIdAsync(assigneeId, ct);
        if (assignee is null || !assignee.IsAdmin || assignee.StatusId == ParticipantStatus.Banned)
        {
            return Error.Validation("invalid_assignee", "Người được giao phải là quản trị viên.");
        }

        var previous = conversation.AssignedAdminParticipantId;
        conversation.AssignTo(assignee.Id);
        var joined = conversation.FindMember(assignee.Id) is null;
        conversation.EnsureMember(assignee.Id, clock.UtcNow);
        audit.Record(actor, AdminActions.AssignConversation, AuditTargets.Conversation, conversation.Id.ToString("D"), new { from = previous, to = assignee.Id });
        await unitOfWork.SaveChangesAsync(ct);

        if (joined)
        {
            await notifier.JoinConversationAsync(conversation.Id, [assignee.Id], ct);
        }

        // D-046: mọi admin thấy "Đang xử lý: …" đổi ngay (hộp thư chung), không chỉ thành viên.
        await notifier.AdminInboxUpdatedAsync(conversation.Id, ct);
        return await ConversationStatePublisher.PublishAsync(conversation, notifier, ct);
    }
}
