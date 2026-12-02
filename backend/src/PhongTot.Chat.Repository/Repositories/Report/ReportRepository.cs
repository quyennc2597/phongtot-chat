using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Models;

namespace PhongTot.Chat.Repository.Repositories;

/// <summary>
/// Báo cáo quản lý tin nhắn (chỉ đọc, Dapper). <c>from</c> / <c>to</c> là giờ MÁY CHỦ (cùng chuẩn cột CreatedDate):
/// lọc <c>[from, to)</c>. Tính trực tiếp trên bảng (có index CreatedDate) — đủ nhanh cho khoảng ≤ 1 năm.
/// </summary>
public interface IReportRepository
{
    Task<MessageVolumeReport> GetMessageVolumeAsync(DateTime from, DateTime to, CancellationToken ct);

    Task<IReadOnlyList<SupportFirstReplyRow>> GetSupportFirstRepliesAsync(DateTime from, DateTime to, CancellationToken ct);

    Task<IReadOnlyList<SupportAgentActivityRow>> GetSupportAgentActivityAsync(DateTime from, DateTime to, CancellationToken ct);

    Task<IReadOnlyList<ResponderRow>> GetRespondersAsync(DateTime from, DateTime to, int take, CancellationToken ct);

    Task<BacklogReport> GetBacklogAsync(int minWaitMinutes, int take, CancellationToken ct);

    Task<ModerationReport> GetModerationAsync(DateTime from, DateTime to, CancellationToken ct);
}

public sealed class ReportRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IReportRepository
{
    /// <summary>Tin cuối của khách (1-1) / của người dùng (hỗ trợ), hội thoại đang mở, chưa ai trả lời. Giờ chờ tính theo GETDATE().</summary>
    private const string BacklogFrom = """
        FROM dbo.Conversations c
        JOIN dbo.Messages lm ON lm.ConversationId = c.Id AND lm.Id = c.LastMessageId
        JOIN dbo.ChatParticipants sp ON sp.Id = lm.SenderParticipantId
        """;

    private const string BacklogWhere = """
        WHERE c.StatusId = 1 AND c.IsDeleted = 0 AND lm.StatusId = 1
          AND ((c.TypeId = 2 AND sp.AppTypeId <> 4) OR (c.TypeId = 1 AND sp.AppTypeId = 1))
        """;

    /// <summary>Người cần trả lời trong hội thoại 1-1 (thành viên còn lại); hội thoại hỗ trợ → NULL (= Phòng Tốt Hỗ trợ).</summary>
    private const string WaitingForApply = """
        OUTER APPLY (SELECT TOP (1) op.Id, op.DisplayName, op.AppTypeId
                     FROM dbo.ConversationMembers om
                     JOIN dbo.ChatParticipants op ON op.Id = om.ParticipantId
                     WHERE c.TypeId = 1 AND om.ConversationId = c.Id AND om.ParticipantId <> sp.Id
                     ORDER BY om.ParticipantId) w
        """;

    public async Task<MessageVolumeReport> GetMessageVolumeAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var range = new { From = from, To = to };
        var days = await QueryAsync<MessageVolumeDay>(
            $"""
            SELECT {DayOf("m.CreatedDate")} AS Day,
                   COUNT(*) AS Total,
                   SUM(CASE WHEN p.AppTypeId = 1 THEN 1 ELSE 0 END) AS Customer,
                   SUM(CASE WHEN p.AppTypeId = 2 THEN 1 ELSE 0 END) AS Broker,
                   SUM(CASE WHEN p.AppTypeId = 3 THEN 1 ELSE 0 END) AS Host,
                   SUM(CASE WHEN p.AppTypeId = 4 THEN 1 ELSE 0 END) AS Admin,
                   SUM(CASE WHEN m.SenderParticipantId IS NULL THEN 1 ELSE 0 END) AS System,
                   COUNT(DISTINCT m.SenderParticipantId) AS ActiveSenders
            FROM dbo.Messages m
            LEFT JOIN dbo.ChatParticipants p ON p.Id = m.SenderParticipantId
            WHERE m.CreatedDate >= @From AND m.CreatedDate < @To
            GROUP BY CAST(m.CreatedDate AS date)
            ORDER BY Day;
            """,
            range,
            ct);
        var newConversations = await QueryAsync<CountByText>(
            $"""
            SELECT {DayOf("c.CreatedDate")} AS [Key], COUNT(*) AS [Count]
            FROM dbo.Conversations c
            WHERE c.CreatedDate >= @From AND c.CreatedDate < @To
            GROUP BY CAST(c.CreatedDate AS date);
            """,
            range,
            ct);
        var byType = await QueryAsync<CountByKey>(
            """
            SELECT m.TypeId AS [Key], COUNT(*) AS [Count]
            FROM dbo.Messages m
            WHERE m.CreatedDate >= @From AND m.CreatedDate < @To
            GROUP BY m.TypeId
            ORDER BY [Count] DESC;
            """,
            range,
            ct);
        var totals = (await QueryAsync<MessageVolumeTotals>(
            """
            SELECT COUNT(*) AS Messages,
                   COUNT(DISTINCT m.SenderParticipantId) AS ActiveSenders,
                   COUNT(DISTINCT m.ConversationId) AS ActiveConversations,
                   SUM(CASE WHEN m.IsDeleted = 1 THEN 1 ELSE 0 END) AS Recalled,
                   (SELECT COUNT(*) FROM dbo.Conversations c WHERE c.CreatedDate >= @From AND c.CreatedDate < @To) AS NewConversations
            FROM dbo.Messages m
            WHERE m.CreatedDate >= @From AND m.CreatedDate < @To;
            """,
            range,
            ct))[0];

        // Đủ mọi ngày trong kỳ (ngày không có tin = 0) để biểu đồ liền mạch.
        var byDay = days.ToDictionary(d => d.Day, StringComparer.Ordinal);
        var created = newConversations.ToDictionary(c => c.Key, c => c.Count, StringComparer.Ordinal);
        var series = new List<MessageVolumeDay>();
        for (var day = from.Date; day < to; day = day.AddDays(1))
        {
            var key = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            var row = byDay.TryGetValue(key, out var d) ? d : new MessageVolumeDay { Day = key };
            series.Add(row with { NewConversations = created.GetValueOrDefault(key) });
        }

        return new MessageVolumeReport(totals, series, byType);
    }

    public Task<IReadOnlyList<SupportFirstReplyRow>> GetSupportFirstRepliesAsync(DateTime from, DateTime to, CancellationToken ct) =>
        QueryAsync<SupportFirstReplyRow>(
            """
            WITH asked AS (
                SELECT c.Id, c.StatusId, fu.CreatedDate AS AskedAt
                FROM dbo.Conversations c
                CROSS APPLY (SELECT TOP (1) m.CreatedDate
                             FROM dbo.Messages m
                             JOIN dbo.ChatParticipants p ON p.Id = m.SenderParticipantId
                             WHERE m.ConversationId = c.Id AND p.AppTypeId <> 4
                             ORDER BY m.Id) fu
                WHERE c.TypeId = 2 AND c.CreatedDate >= @From AND c.CreatedDate < @To
            )
            SELECT a.Id AS ConversationId, a.StatusId, r.SenderParticipantId AS AgentParticipantId,
                   CAST(DATEDIFF(second, a.AskedAt, r.CreatedDate) / 60.0 AS float) AS FirstReplyMinutes
            FROM asked a
            OUTER APPLY (SELECT TOP (1) m.CreatedDate, m.SenderParticipantId
                         FROM dbo.Messages m
                         JOIN dbo.ChatParticipants p ON p.Id = m.SenderParticipantId
                         WHERE m.ConversationId = a.Id AND p.AppTypeId = 4 AND m.CreatedDate >= a.AskedAt
                         ORDER BY m.Id) r;
            """,
            new { From = from, To = to },
            ct);

    public Task<IReadOnlyList<SupportAgentActivityRow>> GetSupportAgentActivityAsync(DateTime from, DateTime to, CancellationToken ct) =>
        QueryAsync<SupportAgentActivityRow>(
            """
            WITH sent AS (
                SELECT m.SenderParticipantId AS ParticipantId, COUNT(*) AS MessagesSent
                FROM dbo.Messages m
                JOIN dbo.ChatParticipants p ON p.Id = m.SenderParticipantId AND p.AppTypeId = 4
                WHERE m.CreatedDate >= @From AND m.CreatedDate < @To
                GROUP BY m.SenderParticipantId
            ),
            resolved AS (
                SELECT a.AdminParticipantId AS ParticipantId, COUNT(*) AS Resolved
                FROM dbo.AdminAuditLogs a
                WHERE a.Action = 'conversation.resolve' AND a.CreatedDate >= @From AND a.CreatedDate < @To
                GROUP BY a.AdminParticipantId
            ),
            ids AS (SELECT ParticipantId FROM sent UNION SELECT ParticipantId FROM resolved)
            SELECT i.ParticipantId, p.DisplayName, COALESCE(s.MessagesSent, 0) AS MessagesSent, COALESCE(r.Resolved, 0) AS Resolved
            FROM ids i
            JOIN dbo.ChatParticipants p ON p.Id = i.ParticipantId
            LEFT JOIN sent s ON s.ParticipantId = i.ParticipantId
            LEFT JOIN resolved r ON r.ParticipantId = i.ParticipantId;
            """,
            new { From = from, To = to },
            ct);

    public Task<IReadOnlyList<ResponderRow>> GetRespondersAsync(DateTime from, DateTime to, int take, CancellationToken ct) =>
        QueryAsync<ResponderRow>(
            """
            WITH opened AS (
                SELECT c.Id, fm.SenderParticipantId AS CustomerId, fm.CreatedDate AS AskedAt
                FROM dbo.Conversations c
                CROSS APPLY (SELECT TOP (1) m.SenderParticipantId, m.CreatedDate
                             FROM dbo.Messages m
                             WHERE m.ConversationId = c.Id AND m.SenderParticipantId IS NOT NULL
                             ORDER BY m.Id) fm
                JOIN dbo.ChatParticipants cp ON cp.Id = fm.SenderParticipantId AND cp.AppTypeId = 1
                WHERE c.TypeId = 1 AND fm.CreatedDate >= @From AND fm.CreatedDate < @To
            ),
            pairs AS (
                SELECT o.Id, o.AskedAt, mem.ParticipantId AS ResponderId
                FROM opened o
                JOIN dbo.ConversationMembers mem ON mem.ConversationId = o.Id AND mem.ParticipantId <> o.CustomerId
            )
            SELECT TOP (@Take) x.ResponderId AS ParticipantId, rp.DisplayName, rp.AppTypeId,
                   COUNT(*) AS Received,
                   SUM(CASE WHEN r.CreatedDate IS NOT NULL THEN 1 ELSE 0 END) AS Replied,
                   AVG(CASE WHEN r.CreatedDate IS NOT NULL THEN CAST(DATEDIFF(second, x.AskedAt, r.CreatedDate) / 60.0 AS float) END) AS AvgFirstReplyMinutes
            FROM pairs x
            JOIN dbo.ChatParticipants rp ON rp.Id = x.ResponderId AND rp.AppTypeId IN (2, 3)
            OUTER APPLY (SELECT TOP (1) m.CreatedDate
                         FROM dbo.Messages m
                         WHERE m.ConversationId = x.Id AND m.SenderParticipantId = x.ResponderId AND m.CreatedDate >= x.AskedAt
                         ORDER BY m.Id) r
            GROUP BY x.ResponderId, rp.DisplayName, rp.AppTypeId
            ORDER BY Received DESC, ParticipantId;
            """,
            new { From = from, To = to, Take = take },
            ct);

    public async Task<BacklogReport> GetBacklogAsync(int minWaitMinutes, int take, CancellationToken ct)
    {
        var summary = (await QueryAsync<BacklogSummary>(
            $"""
            SELECT COUNT(*) AS Total,
                   SUM(CASE WHEN DATEDIFF(minute, lm.CreatedDate, GETDATE()) < 60 THEN 1 ELSE 0 END) AS Under1Hour,
                   SUM(CASE WHEN DATEDIFF(minute, lm.CreatedDate, GETDATE()) BETWEEN 60 AND 239 THEN 1 ELSE 0 END) AS From1To4Hours,
                   SUM(CASE WHEN DATEDIFF(minute, lm.CreatedDate, GETDATE()) BETWEEN 240 AND 1439 THEN 1 ELSE 0 END) AS From4To24Hours,
                   SUM(CASE WHEN DATEDIFF(minute, lm.CreatedDate, GETDATE()) >= 1440 THEN 1 ELSE 0 END) AS Over24Hours,
                   SUM(CASE WHEN c.TypeId = 2 THEN 1 ELSE 0 END) AS Support,
                   SUM(CASE WHEN c.TypeId = 1 THEN 1 ELSE 0 END) AS Direct
            {BacklogFrom}
            {BacklogWhere};
            """,
            null,
            ct))[0];
        var rows = await QueryAsync<BacklogRow>(
            $"""
            SELECT TOP (@Take) c.Id AS ConversationId, c.TypeId, c.ContextTitle, c.LastMessagePreview, lm.CreatedDate AS LastMessageAt,
                   DATEDIFF(minute, lm.CreatedDate, GETDATE()) AS WaitingMinutes,
                   sp.Id AS SenderParticipantId, sp.DisplayName AS SenderName, sp.AppTypeId AS SenderAppTypeId,
                   w.Id AS WaitingForParticipantId, w.DisplayName AS WaitingForName, w.AppTypeId AS WaitingForAppTypeId
            {BacklogFrom}
            {WaitingForApply}
            {BacklogWhere}
              AND lm.CreatedDate <= DATEADD(minute, -@MinWait, GETDATE())
            ORDER BY lm.CreatedDate;
            """,
            new { MinWait = minWaitMinutes, Take = take },
            ct);
        return new BacklogReport(summary, rows.Select(r => r with { LastMessageAt = DbTime.FromDb(r.LastMessageAt) }).ToList());
    }

    public async Task<ModerationReport> GetModerationAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var range = new { From = from, To = to };
        var events = await QueryAsync<ModerationEventRow>(
            $"""
            SELECT {DayOf("m.CreatedDate")} AS Day, 'flagged' AS Kind, COUNT(*) AS [Count]
            FROM dbo.Messages m WHERE m.FlagReason IS NOT NULL AND m.CreatedDate >= @From AND m.CreatedDate < @To
            GROUP BY CAST(m.CreatedDate AS date)
            UNION ALL
            SELECT {DayOf("m.UpdatedDate")}, 'hidden', COUNT(*)
            FROM dbo.Messages m WHERE m.StatusId = 2 AND m.UpdatedDate >= @From AND m.UpdatedDate < @To
            GROUP BY CAST(m.UpdatedDate AS date)
            UNION ALL
            SELECT {DayOf("m.UpdatedDate")}, 'recalled', COUNT(*)
            FROM dbo.Messages m WHERE m.StatusId = 3 AND m.UpdatedDate >= @From AND m.UpdatedDate < @To
            GROUP BY CAST(m.UpdatedDate AS date)
            UNION ALL
            SELECT {DayOf("r.CreatedDate")}, 'reports', COUNT(*)
            FROM dbo.MessageReports r WHERE r.CreatedDate >= @From AND r.CreatedDate < @To
            GROUP BY CAST(r.CreatedDate AS date);
            """,
            range,
            ct);
        var openReports = await ScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.MessageReports r WHERE r.StatusId = 1 AND r.CreatedDate >= @From AND r.CreatedDate < @To;", range, ct);
        var restrictions = await ScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.AdminAuditLogs a WHERE a.Action = 'participant.status' AND a.CreatedDate >= @From AND a.CreatedDate < @To;", range, ct);
        var flagReasons = await QueryAsync<CountByText>(
            """
            SELECT m.FlagReason AS [Key], COUNT(*) AS [Count]
            FROM dbo.Messages m WHERE m.FlagReason IS NOT NULL AND m.CreatedDate >= @From AND m.CreatedDate < @To
            GROUP BY m.FlagReason ORDER BY [Count] DESC;
            """,
            range,
            ct);
        var reportReasons = await QueryAsync<CountByKey>(
            """
            SELECT r.Reason AS [Key], COUNT(*) AS [Count]
            FROM dbo.MessageReports r WHERE r.CreatedDate >= @From AND r.CreatedDate < @To
            GROUP BY r.Reason ORDER BY [Count] DESC;
            """,
            range,
            ct);
        var topReported = await QueryAsync<ReportedParticipantRow>(
            """
            SELECT TOP (20) p.Id AS ParticipantId, p.DisplayName, p.AppTypeId, p.StatusId,
                   COUNT(*) AS Reports,
                   (SELECT COUNT(*) FROM dbo.Messages h
                    WHERE h.SenderParticipantId = p.Id AND h.StatusId = 2 AND h.UpdatedDate >= @From AND h.UpdatedDate < @To) AS HiddenMessages
            FROM dbo.MessageReports r
            JOIN dbo.Messages m ON m.Id = r.MessageId
            JOIN dbo.ChatParticipants p ON p.Id = m.SenderParticipantId
            WHERE r.CreatedDate >= @From AND r.CreatedDate < @To
            GROUP BY p.Id, p.DisplayName, p.AppTypeId, p.StatusId
            ORDER BY Reports DESC, p.Id;
            """,
            range,
            ct);

        var days = new List<ModerationDay>();
        for (var d = from.Date; d < to; d = d.AddDays(1))
        {
            var key = d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            int Count(string kind) => events.Where(e => string.Equals(e.Day, key, StringComparison.Ordinal) && string.Equals(e.Kind, kind, StringComparison.Ordinal)).Sum(e => e.Count);
            days.Add(new ModerationDay { Day = key, Flagged = Count("flagged"), Hidden = Count("hidden"), Recalled = Count("recalled"), Reports = Count("reports") });
        }

        var totals = new ModerationTotals
        {
            Flagged = days.Sum(d => d.Flagged),
            Hidden = days.Sum(d => d.Hidden),
            Recalled = days.Sum(d => d.Recalled),
            Reports = days.Sum(d => d.Reports),
            ReportsOpen = openReports,
            Restrictions = restrictions,
        };
        return new ModerationReport(totals, days, flagReasons, reportReasons, topReported);
    }

    /// <summary>Ngày (yyyy-MM-dd) theo giờ máy chủ của một cột thời gian — dùng trong SELECT / GROUP BY.</summary>
    private static string DayOf(string column) => $"CONVERT(char(10), CAST({column} AS date), 23)";

    private sealed record ModerationEventRow(string Day, string Kind, int Count);
}
