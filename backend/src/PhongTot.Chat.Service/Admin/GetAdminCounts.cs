using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin;

/// <summary>(Admin) Số đếm cho sidebar: hộp thư của tôi, chưa đọc, đang giám sát, bị gắn cờ, báo cáo mở.</summary>
public sealed record GetAdminCountsQuery;

public sealed partial class AdminService
{
    public async Task<Result<MonitorCountsDto>> GetCountsAsync(Actor actor, GetAdminCountsQuery query, CancellationToken ct)
    {
        if (AdminGuard.CheckMonitor(actor) is { } denied)
        {
            return denied;
        }

        return await conversations.GetAdminCountsAsync(actor.ParticipantId, ct);
    }
}
