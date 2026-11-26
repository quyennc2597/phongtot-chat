using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Admin;
using PhongTot.Chat.Service.Files;
using PhongTot.Chat.Service.Notifications;

namespace PhongTot.Chat.Service.Integrations.Jobs;

/// <summary>Cấu hình "Hangfire".</summary>
public sealed class HangfireOptions
{
    public const string SectionName = "Hangfire";

    /// <summary>false → chạy job ngay trong tiến trình (dev/test không có SQL Server cho Hangfire).</summary>
    public bool Enabled { get; set; } = true;

    public string SchemaName { get; set; } = "hangfire";

    /// <summary>Cron (UTC) dọn file mồ côi — mặc định 20:00 UTC = 03:00 giờ Việt Nam.</summary>
    public string CleanupCron { get; set; } = "0 20 * * *";

    public int WorkerCount { get; set; } = 4;

    /// <summary>Bật dashboard tại /hangfire (chỉ admin).</summary>
    public bool DashboardEnabled { get; set; }
}

/// <summary>Các job nền. Hangfire tạo scope DI cho mỗi lần chạy; CancellationToken là token tắt server.</summary>
public sealed class ChatJobs(
    INotificationService notifications,
    IBroadcastService broadcasts,
    IFileService files)
{
    public const string CleanupJobId = "cleanup-orphan-files";

    [AutomaticRetry(Attempts = 3)]
    public Task<int> SendMessagePushAsync(long messageId, CancellationToken ct) =>
        notifications.SendMessagePushAsync(new SendMessagePushCommand(messageId), ct);

    [AutomaticRetry(Attempts = 0)]
    public Task<int> RunBroadcastAsync(long broadcastId, CancellationToken ct) =>
        broadcasts.RunAsync(new RunBroadcastCommand(broadcastId), ct);

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public Task<int> CleanupOrphanFilesAsync(CancellationToken ct) =>
        files.CleanupOrphanFilesAsync(new CleanupOrphanFilesCommand(), ct);
}

/// <summary>IBackgroundJobs qua Hangfire (lưu SQL Server, bền khi restart).</summary>
public sealed class HangfireBackgroundJobs(IBackgroundJobClient client) : IBackgroundJobs
{
    public void EnqueueMessagePush(long messageId) =>
        client.Enqueue<ChatJobs>(j => j.SendMessagePushAsync(messageId, CancellationToken.None));

    public void ScheduleBroadcast(long broadcastId, DateTime runAtUtc) =>
        client.Schedule<ChatJobs>(j => j.RunBroadcastAsync(broadcastId, CancellationToken.None), new DateTimeOffset(DateTime.SpecifyKind(runAtUtc, DateTimeKind.Utc)));
}

/// <summary>
/// Dự phòng khi <c>Hangfire:Enabled=false</c>: chạy job trong tiến trình (scope DI riêng, không bền khi restart).
/// Chỉ dùng cho dev/test.
/// </summary>
public sealed partial class InProcessBackgroundJobs(IServiceScopeFactory scopes, TimeProvider time, ILogger<InProcessBackgroundJobs> logger) : IBackgroundJobs
{
    public void EnqueueMessagePush(long messageId) =>
        Run(TimeSpan.Zero, (jobs, ct) => jobs.SendMessagePushAsync(messageId, ct));

    public void ScheduleBroadcast(long broadcastId, DateTime runAtUtc)
    {
        var delay = runAtUtc - time.GetUtcNow().UtcDateTime;
        Run(delay > TimeSpan.Zero ? delay : TimeSpan.Zero, (jobs, ct) => jobs.RunBroadcastAsync(broadcastId, ct));
    }

    private void Run(TimeSpan delay, Func<ChatJobs, CancellationToken, Task<int>> job) =>
        _ = Task.Run(async () =>
        {
            try
            {
                if (delay > TimeSpan.Zero)
                {
                    await Task.Delay(delay, time);
                }

                await using var scope = scopes.CreateAsyncScope();
                await job(scope.ServiceProvider.GetRequiredService<ChatJobs>(), CancellationToken.None);
            }
            catch (Exception ex)
            {
                LogFailed(logger, ex);
            }
        });

    [LoggerMessage(EventId = 8001, Level = LogLevel.Error, Message = "Job nền (in-process) thất bại")]
    private static partial void LogFailed(ILogger logger, Exception ex);
}
