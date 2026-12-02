using System.Globalization;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin.Reports;

/// <summary>Khoảng ngày báo cáo (ngày theo giờ máy chủ, gồm cả 2 đầu). Bỏ trống → 30 ngày gần nhất tính tới hôm nay.</summary>
public sealed record ReportPeriodQuery(DateOnly? From, DateOnly? To);

/// <summary>Hội thoại tồn đọng: chỉ liệt kê hội thoại đã chờ ≥ <see cref="MinWaitMinutes"/> phút (phần tóm tắt đếm tất cả).</summary>
public sealed record BacklogQuery(int? MinWaitMinutes, int? Limit);

/// <summary>
/// 5 báo cáo quản lý tin nhắn cho admin (D-038): lưu lượng, chất lượng hỗ trợ, môi giới / chủ nhà trả lời khách,
/// hội thoại tồn đọng, kiểm duyệt &amp; vi phạm. Chỉ đọc; quyền = quyền giám sát của admin.
/// </summary>
public interface IReportService
{
    Task<Result<MessageVolumeReport>> GetMessageVolumeAsync(Actor actor, ReportPeriodQuery query, CancellationToken ct);

    Task<Result<SupportReport>> GetSupportAsync(Actor actor, ReportPeriodQuery query, CancellationToken ct);

    Task<Result<ResponderReport>> GetRespondersAsync(Actor actor, ReportPeriodQuery query, CancellationToken ct);

    Task<Result<BacklogReport>> GetBacklogAsync(Actor actor, BacklogQuery query, CancellationToken ct);

    Task<Result<ModerationReport>> GetModerationAsync(Actor actor, ReportPeriodQuery query, CancellationToken ct);
}

/// <inheritdoc cref="IReportService" />
public sealed class ReportService(IReportRepository reports, IClock clock) : IReportService
{
    public const int DefaultDays = 30;
    public const int MaxDays = 366;
    private const int ResponderLimit = 200;

    public async Task<Result<MessageVolumeReport>> GetMessageVolumeAsync(Actor actor, ReportPeriodQuery query, CancellationToken ct)
    {
        if (Validate(actor, query) is { } error)
        {
            return error;
        }

        var (from, to) = Range(query);
        return await reports.GetMessageVolumeAsync(from, to, ct);
    }

    public async Task<Result<SupportReport>> GetSupportAsync(Actor actor, ReportPeriodQuery query, CancellationToken ct)
    {
        if (Validate(actor, query) is { } error)
        {
            return error;
        }

        var (from, to) = Range(query);
        var rows = await reports.GetSupportFirstRepliesAsync(from, to, ct);
        var activity = await reports.GetSupportAgentActivityAsync(from, to, ct);

        var replied = rows.Where(r => r.FirstReplyMinutes is not null).ToList();
        var minutes = replied.Select(r => r.FirstReplyMinutes!.Value).ToList();
        var firstReplies = replied
            .Where(r => r.AgentParticipantId is not null)
            .GroupBy(r => r.AgentParticipantId!.Value)
            .ToDictionary(g => g.Key, g => (Count: g.Count(), Avg: Round(g.Average(x => x.FirstReplyMinutes!.Value))));
        var agents = activity
            .Select(a => new SupportAgentRow(
                a.ParticipantId,
                a.DisplayName,
                firstReplies.TryGetValue(a.ParticipantId, out var f) ? f.Count : 0,
                firstReplies.TryGetValue(a.ParticipantId, out var g) ? g.Avg : null,
                a.MessagesSent,
                a.Resolved))
            .OrderByDescending(a => a.MessagesSent)
            .ThenBy(a => a.ParticipantId)
            .ToList();

        return new SupportReport(
            Conversations: rows.Count,
            Replied: replied.Count,
            Unreplied: rows.Count - replied.Count,
            AvgFirstReplyMinutes: minutes.Count == 0 ? null : Round(minutes.Average()),
            MedianFirstReplyMinutes: Median(minutes),
            RepliedWithin5MinutesPercent: Percent(minutes.Count(m => m <= 5), rows.Count),
            RepliedWithin1HourPercent: Percent(minutes.Count(m => m <= 60), rows.Count),
            Resolved: agents.Sum(a => a.Resolved),
            Agents: agents);
    }

    public async Task<Result<ResponderReport>> GetRespondersAsync(Actor actor, ReportPeriodQuery query, CancellationToken ct)
    {
        if (Validate(actor, query) is { } error)
        {
            return error;
        }

        var (from, to) = Range(query);
        var rows = await reports.GetRespondersAsync(from, to, ResponderLimit, ct);
        var received = rows.Sum(r => r.Received);
        var replied = rows.Sum(r => r.Replied);
        var weighted = rows.Where(r => r.AvgFirstReplyMinutes is not null && r.Replied > 0).ToList();
        double? avg = weighted.Count == 0
            ? null
            : Round(weighted.Sum(r => r.AvgFirstReplyMinutes!.Value * r.Replied) / weighted.Sum(r => r.Replied));
        return new ResponderReport(
            received,
            replied,
            Percent(replied, received),
            avg,
            rows.Select(r => r with { AvgFirstReplyMinutes = r.AvgFirstReplyMinutes is { } v ? Round(v) : null }).ToList());
    }

    public async Task<Result<BacklogReport>> GetBacklogAsync(Actor actor, BacklogQuery query, CancellationToken ct)
    {
        if (AdminGuard.CheckMonitor(actor) is { } denied)
        {
            return denied;
        }

        var minWait = Math.Clamp(query.MinWaitMinutes ?? 0, 0, 60 * 24 * 30);
        var limit = Math.Clamp(query.Limit ?? 200, 1, 500);
        return await reports.GetBacklogAsync(minWait, limit, ct);
    }

    public async Task<Result<ModerationReport>> GetModerationAsync(Actor actor, ReportPeriodQuery query, CancellationToken ct)
    {
        if (Validate(actor, query) is { } error)
        {
            return error;
        }

        var (from, to) = Range(query);
        return await reports.GetModerationAsync(from, to, ct);
    }

    /// <summary>Hôm nay theo giờ máy chủ (DB lưu giờ máy chủ — D-035).</summary>
    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(clock.UtcNow, DateTimeKind.Utc), TimeZoneInfo.Local));

    private Error? Validate(Actor actor, ReportPeriodQuery query)
    {
        if (AdminGuard.CheckMonitor(actor) is { } denied)
        {
            return denied;
        }

        var (from, to) = Days(query);
        if (from > to)
        {
            return Error.Validation("invalid_period", "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxDays)
        {
            return Error.Validation("period_too_long", string.Create(CultureInfo.InvariantCulture, $"Khoảng thời gian tối đa {MaxDays} ngày."));
        }

        return null;
    }

    private (DateOnly From, DateOnly To) Days(ReportPeriodQuery query)
    {
        var to = query.To ?? Today;
        var from = query.From ?? to.AddDays(-(DefaultDays - 1));
        return (from, to);
    }

    /// <summary>[from 00:00, to + 1 ngày 00:00) theo giờ máy chủ.</summary>
    private (DateTime From, DateTime To) Range(ReportPeriodQuery query)
    {
        var (from, to) = Days(query);
        return (from.ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }

    private static double Round(double value) => Math.Round(value, 1);

    private static double? Percent(int part, int total) => total == 0 ? null : Math.Round(part * 100.0 / total, 1);

    private static double? Median(List<double> values)
    {
        if (values.Count == 0)
        {
            return null;
        }

        values.Sort();
        var mid = values.Count / 2;
        return Round(values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2);
    }
}
