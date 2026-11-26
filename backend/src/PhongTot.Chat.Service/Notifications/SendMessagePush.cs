using System.Globalization;
using Microsoft.Extensions.Logging;
using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.Service.Notifications;

/// <summary>
/// Job Hangfire sau khi gửi tin: push FCM cho các thành viên KHÁC người gửi đang offline và không tắt thông báo.
/// Token FCM chết (Unregistered/InvalidArgument) bị xoá.
/// </summary>
public sealed record SendMessagePushCommand(long MessageId);

public sealed partial class NotificationService
{
    public async Task<int> SendMessagePushAsync(SendMessagePushCommand command, CancellationToken ct)
    {
        var message = await messages.FindByIdAsync(command.MessageId, ct);
        if (message is null || !message.IsVisible)
        {
            return 0;
        }

        var conversation = await conversations.GetByIdAsync(message.ConversationId, ct);
        if (conversation is null)
        {
            return 0;
        }

        var now = clock.UtcNow;
        var recipients = conversation.Members
            .Where(m => m.ParticipantId != message.SenderParticipantId && !m.IsMuted(now) && !presence.IsOnline(m.ParticipantId))
            .Select(m => m.ParticipantId)
            .ToList();
        if (recipients.Count == 0)
        {
            return 0;
        }

        var title = await ResolveTitleAsync(message, ct);
        var data = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["type"] = "chat:message",
            ["conversationId"] = conversation.Id.ToString("D"),
            ["messageId"] = message.Id.ToString(CultureInfo.InvariantCulture),
        };

        var sent = await dispatcher.SendToParticipantsAsync(recipients, new PushMessage(title, message.BuildPreview(), data), ct);
        LogPushed(logger, message.Id, sent);
        return sent;
    }

    private async Task<string> ResolveTitleAsync(Message message, CancellationToken ct)
    {
        if (message.SenderParticipantId is not { } senderId)
        {
            return SupportIdentity.DisplayName;
        }

        var sender = await participants.FindByIdAsync(senderId, ct);
        return sender is null || sender.IsAdmin ? SupportIdentity.DisplayName : sender.DisplayName;
    }

    [LoggerMessage(EventId = 4001, Level = LogLevel.Debug, Message = "Push cho message {MessageId}: {Sent} thiết bị")]
    private static partial void LogPushed(ILogger logger, long messageId, int sent);
}

/// <summary>Gửi push theo lô cho danh sách participant và dọn token chết. Dùng chung cho tin nhắn và thông báo hàng loạt.</summary>
public sealed class PushDispatcher(IDeviceRepository devices, IUnitOfWork unitOfWork, IPushSender sender)
{
    /// <summary>FCM multicast tối đa 500 token / lần.</summary>
    public const int MaxTokensPerCall = 500;

    public async Task<int> SendToParticipantsAsync(IReadOnlyCollection<long> participantIds, PushMessage message, CancellationToken ct)
    {
        if (participantIds.Count == 0)
        {
            return 0;
        }

        var tokens = await devices.GetByParticipantsAsync(participantIds, ct);
        var sent = 0;
        var removed = false;
        foreach (var chunk in tokens.Chunk(MaxTokensPerCall))
        {
            var dead = await sender.SendAsync(chunk.Select(d => d.Token).ToList(), message, ct);
            var deadSet = new HashSet<string>(dead, StringComparer.Ordinal);
            sent += chunk.Length - deadSet.Count;
            foreach (var device in chunk.Where(d => deadSet.Contains(d.Token)))
            {
                devices.Remove(device);
                removed = true;
            }
        }

        if (removed)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        return sent;
    }
}
