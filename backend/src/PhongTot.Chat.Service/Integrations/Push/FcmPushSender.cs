using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Microsoft.Extensions.Logging;
using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.Service.Integrations.Push;

/// <summary>Cấu hình "Firebase". Không cấu hình → dùng <see cref="NoopPushSender"/>.</summary>
public sealed class FirebaseOptions
{
    public const string SectionName = "Firebase";

    /// <summary>Đường dẫn file service account JSON (biến môi trường <c>Firebase__CredentialsPath</c>).</summary>
    public string? CredentialsPath { get; set; }

    /// <summary>Nội dung JSON service account (thay cho file).</summary>
    public string? CredentialsJson { get; set; }

    public string? ProjectId { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(CredentialsPath) || !string.IsNullOrWhiteSpace(CredentialsJson);
}

/// <summary>Gửi push qua FCM (multicast ≤ 500 token). Trả về token chết (Unregistered / InvalidArgument) để xoá.</summary>
public sealed partial class FcmPushSender(FirebaseApp app, ILogger<FcmPushSender> logger) : IPushSender
{
    private readonly FirebaseMessaging _messaging = FirebaseMessaging.GetMessaging(app);

    public async Task<IReadOnlyList<string>> SendAsync(IReadOnlyCollection<string> tokens, PushMessage message, CancellationToken ct)
    {
        if (tokens.Count == 0)
        {
            return [];
        }

        var tokenList = tokens.ToList();
        var multicast = new MulticastMessage
        {
            Tokens = tokenList,
            Notification = new Notification { Title = message.Title, Body = message.Body },
            Data = message.Data,
            Android = new AndroidConfig { Priority = Priority.High },
            Apns = new ApnsConfig { Aps = new Aps { Sound = "default" } },
        };

        try
        {
            var response = await _messaging.SendEachForMulticastAsync(multicast, ct);
            var dead = new List<string>();
            for (var i = 0; i < response.Responses.Count; i++)
            {
                var r = response.Responses[i];
                if (!r.IsSuccess && r.Exception?.MessagingErrorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument or MessagingErrorCode.SenderIdMismatch)
                {
                    dead.Add(tokenList[i]);
                }
            }

            LogSent(logger, response.SuccessCount, response.FailureCount, dead.Count);
            return dead;
        }
        catch (FirebaseMessagingException ex)
        {
            LogFailed(logger, ex, ex.MessagingErrorCode?.ToString() ?? "unknown");
            return [];
        }
    }

    [LoggerMessage(EventId = 6001, Level = LogLevel.Debug, Message = "FCM: {Success} thành công, {Failure} lỗi, {Dead} token chết")]
    private static partial void LogSent(ILogger logger, int success, int failure, int dead);

    [LoggerMessage(EventId = 6002, Level = LogLevel.Warning, Message = "FCM gửi thất bại ({Code})")]
    private static partial void LogFailed(ILogger logger, Exception ex, string code);
}

/// <summary>Dùng khi chưa cấu hình Firebase (dev / test): không gửi gì.</summary>
public sealed partial class NoopPushSender(ILogger<NoopPushSender> logger) : IPushSender
{
    public Task<IReadOnlyList<string>> SendAsync(IReadOnlyCollection<string> tokens, PushMessage message, CancellationToken ct)
    {
        LogSkipped(logger, tokens.Count);
        return Task.FromResult<IReadOnlyList<string>>([]);
    }

    [LoggerMessage(EventId = 6003, Level = LogLevel.Debug, Message = "Firebase chưa cấu hình: bỏ qua push cho {Count} token")]
    private static partial void LogSkipped(ILogger logger, int count);
}
