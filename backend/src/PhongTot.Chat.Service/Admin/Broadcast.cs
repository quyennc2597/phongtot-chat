using System.Globalization;
using FluentValidation;
using Microsoft.Extensions.Logging;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin;

/// <summary>
/// (Admin) Tạo thông báo hàng loạt tới một hoặc nhiều nhóm (Khách / Môi giới / Chủ nhà). Gửi bằng job Hangfire
/// vào <see cref="ScheduledAt"/> (null = ngay). Hiện gửi qua push FCM.
/// </summary>
public sealed record CreateBroadcastCommand(string Title, string Body, IReadOnlyList<AppType> Targets, DateTime? ScheduledAt);

public sealed record BroadcastDto(long Id, string Title, BroadcastStatus StatusId, DateTime ScheduledAt, int SentCount);

public sealed class CreateBroadcastValidator : AbstractValidator<CreateBroadcastCommand>
{
    public CreateBroadcastValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Targets).NotEmpty().WithMessage("Chọn ít nhất một nhóm nhận.");
        RuleForEach(x => x.Targets).Must(t => t is AppType.Customer or AppType.Broker or AppType.Host)
            .WithMessage("Nhóm nhận không hợp lệ.");
    }
}

public sealed partial class BroadcastService
{
    public async Task<Result<BroadcastDto>> CreateAsync(Actor actor, CreateBroadcastCommand command, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        if (await createValidator.CheckAsync(command, ct) is { } invalid)
        {
            return invalid;
        }

        var now = clock.UtcNow;
        var runAt = command.ScheduledAt is { } at && at.ToUniversalTime() > now ? at.ToUniversalTime() : now;
        // L-01: broadcast + audit cùng MỘT transaction (Id identity chỉ có sau lần lưu đầu). Lambda tự tạo lại entity khi retry.
        var broadcast = await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                unitOfWork.ClearTracking();
                var created = Broadcast.Create(command.Title, command.Body, command.Targets.ToList(), runAt, actor.ParticipantId);
                adminRepository.AddBroadcast(created);
                await unitOfWork.SaveChangesAsync(token);

                audit.Record(actor, AdminActions.CreateBroadcast, AuditTargets.Broadcast, created.Id.ToString(CultureInfo.InvariantCulture), new
                {
                    targets = created.TargetAppTypeIds,
                    scheduledAt = runAt,
                });
                await unitOfWork.SaveChangesAsync(token);
                return created;
            },
            ct);

        jobs.ScheduleBroadcast(broadcast.Id, runAt);
        return new BroadcastDto(broadcast.Id, broadcast.Title, broadcast.StatusId, broadcast.ScheduledAt, broadcast.SentCount);
    }
}

/// <summary>Job Hangfire: duyệt người nhận theo keyset (ParticipantId tăng dần, từng lô) và gửi push.</summary>
public sealed record RunBroadcastCommand(long BroadcastId, int BatchSize = 500);

public sealed partial class BroadcastService
{
    public async Task<int> RunAsync(RunBroadcastCommand command, CancellationToken ct)
    {
        var broadcast = await adminRepository.FindBroadcastAsync(command.BroadcastId, ct);
        if (broadcast is null || broadcast.StatusId != BroadcastStatus.Scheduled)
        {
            // Đã chạy / đang chạy (Hangfire retry) → không gửi lại.
            return 0;
        }

        broadcast.MarkSending();
        await unitOfWork.SaveChangesAsync(ct);

        var targets = broadcast.GetTargets();
        var message = new PushMessage(
            broadcast.Title,
            broadcast.Body,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["type"] = "chat:broadcast",
                ["broadcastId"] = broadcast.Id.ToString(CultureInfo.InvariantCulture),
            });

        var sent = 0;
        var afterId = 0L;
        try
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var batch = await participants.GetIdsByAppTypesAsync(targets, afterId, command.BatchSize, ct);
                if (batch.Count == 0)
                {
                    break;
                }

                sent += await dispatcher.SendToParticipantsAsync(batch, message, ct);
                afterId = batch[^1];
                if (batch.Count < command.BatchSize)
                {
                    break;
                }
            }

            broadcast.MarkSent(sent);
            await unitOfWork.SaveChangesAsync(ct);
            LogDone(logger, broadcast.Id, sent);
            return sent;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailed(logger, ex, broadcast.Id, afterId);
            unitOfWork.ClearTracking();
            var reloaded = await adminRepository.FindBroadcastAsync(command.BroadcastId, CancellationToken.None);
            reloaded?.MarkFailed();
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }

    [LoggerMessage(EventId = 5001, Level = LogLevel.Information, Message = "Broadcast {BroadcastId} đã gửi {Sent} thiết bị")]
    private static partial void LogDone(ILogger logger, long broadcastId, int sent);

    [LoggerMessage(EventId = 5002, Level = LogLevel.Error, Message = "Broadcast {BroadcastId} lỗi sau participant {AfterId}")]
    private static partial void LogFailed(ILogger logger, Exception ex, long broadcastId, long afterId);
}
