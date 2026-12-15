using System.Globalization;
using Hdy.Service.Abstractions;
using Microsoft.Extensions.Logging;

namespace Hdy.Service.Notifications;

/// <summary>
/// Job Hangfire sau khi gửi tin: push cho các thành viên KHÁC người gửi đang offline và không tắt thông báo.
/// Gửi qua pfr-api (PhongTot:UsePfrPush) hoặc FCM trực tiếp — xem <see cref="PushDispatcher"/>.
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
        var others = conversation.Members.Where(m => m.ParticipantId != message.SenderParticipantId).ToList();
        var muted = others.Count(m => m.IsMuted(now));
        // Chỉ bỏ người ĐANG XEM đúng hội thoại này. "Còn kết nối" thì vẫn push: WebView chạy nền / đang ở màn khác giữ kết nối.
        var viewing = others.Count(m => !m.IsMuted(now) && presence.IsViewing(m.ParticipantId, conversation.Id));
        var recipients = others
            .Where(m => !m.IsMuted(now) && !presence.IsViewing(m.ParticipantId, conversation.Id))
            .Select(m => m.ParticipantId)
            .ToList();
        if (recipients.Count == 0)
        {
            LogPushed(logger, message.Id, 0, 0, muted, viewing);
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
        LogPushed(logger, message.Id, recipients.Count, sent, muted, viewing);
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

    [LoggerMessage(EventId = 4001, Level = LogLevel.Information,
        Message = "Push message {MessageId}: {Recipients} người nhận, {Sent} thiết bị vào hàng đợi; bỏ qua {Muted} tắt thông báo, {Viewing} đang xem")]
    private static partial void LogPushed(ILogger logger, long messageId, int recipients, int sent, int muted, int viewing);
}

/// <summary>
/// Gửi push theo lô cho danh sách participant. Dùng chung cho tin nhắn và thông báo hàng loạt.
/// Có <see cref="IUserPushSender"/> (PhongTot:UsePfrPush) → gom người nhận theo app và nhờ pfr-api gửi (pfr giữ token);
/// không có → gửi FCM trực tiếp bằng token app đăng ký với chat và dọn token chết.
/// </summary>
public sealed partial class PushDispatcher(
    IDeviceRepository devices,
    IParticipantRepository participants,
    IUnitOfWork unitOfWork,
    IPushSender sender,
    ILogger<PushDispatcher> logger,
    IUserPushSender? userPush = null)
{
    /// <summary>FCM multicast tối đa 500 token / lần.</summary>
    public const int MaxTokensPerCall = 500;

    /// <summary>Số UserName tối đa mỗi lần gọi pfr-api.</summary>
    public const int MaxUsersPerCall = 100;

    /// <summary>App có push qua pfr-api. Admin dùng web nên không gửi.</summary>
    private static readonly AppType[] _pfrPushApps = [AppType.Customer, AppType.Broker, AppType.Host];

    public async Task<int> SendToParticipantsAsync(IReadOnlyCollection<long> participantIds, PushMessage message, CancellationToken ct)
    {
        if (participantIds.Count == 0)
        {
            return 0;
        }

        return userPush is null
            ? await SendByTokensAsync(participantIds, message, ct)
            : await SendViaPfrAsync(userPush, participantIds, message, ct);
    }

    /// <summary>
    /// Một lần gọi cho mỗi (app, lô 100 người). Lỗi một lô không chặn lô khác; chỉ ném lỗi (để Hangfire thử lại)
    /// khi KHÔNG lô nào thành công — tránh gửi trùng cho người đã nhận.
    /// </summary>
    private async Task<int> SendViaPfrAsync(IUserPushSender pfr, IReadOnlyCollection<long> participantIds, PushMessage message, CancellationToken ct)
    {
        var targets = await participants.GetPushTargetsAsync(participantIds, ct);
        var sent = 0;
        var succeeded = 0;
        Exception? firstError = null;
        foreach (var group in targets.Where(t => _pfrPushApps.Contains(t.AppTypeId)).GroupBy(t => t.AppTypeId))
        {
            var userNames = group.Select(t => t.UserName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var chunk in userNames.Chunk(MaxUsersPerCall))
            {
                try
                {
                    sent += await pfr.SendAsync(group.Key, chunk, message, ct);
                    succeeded++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    firstError ??= ex;
                    LogPfrPushFailed(logger, ex, group.Key, chunk.Length);
                }
            }
        }

        if (firstError is not null && succeeded == 0)
        {
            throw new InvalidOperationException("pfr-api không gửi được push.", firstError);
        }

        return sent;
    }

    private async Task<int> SendByTokensAsync(IReadOnlyCollection<long> participantIds, PushMessage message, CancellationToken ct)
    {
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

    [LoggerMessage(EventId = 4002, Level = LogLevel.Warning, Message = "pfr-api gửi push thất bại cho app {AppType} ({Count} người)")]
    private static partial void LogPfrPushFailed(ILogger logger, Exception ex, AppType appType, int count);
}
