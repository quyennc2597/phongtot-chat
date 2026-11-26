using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Messages;

/// <summary>Đánh dấu đã đọc tới LastMessageId. Phát sự kiện "read" để bên kia hiện "Đã xem".</summary>
public sealed record MarkReadCommand(Guid ConversationId, long LastMessageId);

public sealed partial class MessageService
{
    public async Task<Result<Unit>> MarkReadAsync(Actor actor, MarkReadCommand command, CancellationToken ct)
    {
        if (command.LastMessageId <= 0)
        {
            return Error.Validation("validation", "lastMessageId không hợp lệ.");
        }

        var conversation = await conversations.GetByIdAsync(command.ConversationId, ct);
        var member = conversation?.FindMember(actor.ParticipantId);
        if (conversation is null || member is null)
        {
            // Admin giám sát (không phải thành viên) không có con trỏ đọc.
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        var upTo = Math.Min(command.LastMessageId, conversation.LastMessageId ?? 0);
        var remaining = await messages.CountUnreadAfterAsync(conversation.Id, actor.ParticipantId, upTo, ct);
        if (!member.MarkRead(upTo, remaining))
        {
            return Unit.Value;
        }

        await unitOfWork.SaveChangesAsync(ct);
        await notifier.ReadAsync(conversation.Id, actor.ParticipantId, member.LastReadMessageId, ct);
        await notifier.ConversationUpdatedAsync(conversation.Id, [actor.ParticipantId], ct);
        return Unit.Value;
    }
}
