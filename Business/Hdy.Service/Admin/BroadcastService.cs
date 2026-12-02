using FluentValidation;
using Hdy.Service.Abstractions;
using Hdy.Service.Common;
using Hdy.Service.Notifications;
using Microsoft.Extensions.Logging;

namespace Hdy.Service.Admin;

/// <summary>Thông báo hàng loạt: tạo (admin) và chạy gửi (job nền).</summary>
public interface IBroadcastService
{
    Task<Result<BroadcastDto>> CreateAsync(Actor actor, CreateBroadcastCommand command, CancellationToken ct);

    /// <summary>Job Hangfire: gửi push theo lô. Trả về số thiết bị đã gửi.</summary>
    Task<int> RunAsync(RunBroadcastCommand command, CancellationToken ct);
}

/// <inheritdoc cref="IBroadcastService" />
public sealed partial class BroadcastService(
    IAdminRepository adminRepository,
    IParticipantRepository participants,
    IUnitOfWork unitOfWork,
    PushDispatcher dispatcher,
    IBackgroundJobs jobs,
    AdminAuditWriter audit,
    IClock clock,
    IValidator<CreateBroadcastCommand> createValidator,
    ILogger<BroadcastService> logger) : IBroadcastService;
