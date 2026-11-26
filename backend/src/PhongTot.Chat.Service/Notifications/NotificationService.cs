using Microsoft.Extensions.Logging;
using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.Service.Notifications;

/// <summary>Push FCM cho tin nhắn mới (job nền sau khi gửi tin).</summary>
public interface INotificationService
{
    /// <summary>Trả về số thiết bị đã gửi thành công.</summary>
    Task<int> SendMessagePushAsync(SendMessagePushCommand command, CancellationToken ct);
}

/// <inheritdoc cref="INotificationService" />
public sealed partial class NotificationService(
    IMessageRepository messages,
    IConversationRepository conversations,
    IParticipantRepository participants,
    PushDispatcher dispatcher,
    IPresenceTracker presence,
    IClock clock,
    ILogger<NotificationService> logger) : INotificationService;
