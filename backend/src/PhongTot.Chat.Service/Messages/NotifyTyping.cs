using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.Service.Messages;

/// <summary>"Đang gõ…": throttle 3 giây / người / hội thoại, chỉ người được gửi tin (không phát cho admin chỉ giám sát).</summary>
public sealed record NotifyTypingCommand(Guid ConversationId);

public sealed partial class MessageService
{
    /// <summary>Trả true nếu đã phát sự kiện; false nếu bị throttle hoặc không có quyền (im lặng — typing không báo lỗi).</summary>
    public async Task<Result<bool>> NotifyTypingAsync(Actor actor, NotifyTypingCommand command, CancellationToken ct)
    {
        if (command.ConversationId == Guid.Empty || !presence.TryRegisterTyping(actor.ParticipantId, command.ConversationId, clock.UtcNow))
        {
            return false;
        }

        var conversation = await conversations.GetByIdAsync(command.ConversationId, ct);
        if (conversation is null || !ChatPolicy.CanSend(actor, conversation))
        {
            return false;
        }

        var name = actor.IsAdmin ? SupportIdentity.DisplayName : actor.DisplayName;
        await notifier.TypingAsync(conversation.Id, actor.ParticipantId, name, ct);
        return true;
    }
}
