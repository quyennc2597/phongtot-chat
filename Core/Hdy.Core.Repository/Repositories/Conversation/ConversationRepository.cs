using System.Data;
using System.Globalization;
using System.Text;
using Dapper;
using Hdy.Common.Enums;
using Hdy.Domain.Context;
using Hdy.Domain.Entities;
using Hdy.Domain.ValueObjects;
using Hdy.Dto.Models;
using Microsoft.EntityFrameworkCore;

namespace Hdy.Repository.Repositories;

/// <summary>Hội thoại, thành viên và các danh sách đọc (người dùng, hộp thư admin, giám sát).</summary>
public interface IConversationRepository
{
    /// <summary>Tải hội thoại kèm Members (aggregate để ghi).</summary>
    Task<Conversation?> GetByIdAsync(Guid id, CancellationToken ct);

    Task<Conversation?> FindByPairKeyAsync(string pairKey, CancellationToken ct);

    /// <summary>
    /// Hội thoại 1-1 của cặp người dùng (D-050): khóa mới "{min}:{max}", hoặc hội thoại cũ có ngữ cảnh "{min}:{max}:…"
    /// (lấy hội thoại có tin gần nhất). Tìm bằng index UX_Conversations_PairKey (so bằng + LIKE tiền tố).
    /// </summary>
    Task<Conversation?> FindDirectByPairAsync(long participantA, long participantB, CancellationToken ct);

    /// <summary>Hội thoại hỗ trợ (chưa khoá) gần nhất của người dùng — mỗi người một hội thoại với Phòng Tốt Hỗ trợ, mọi phòng / tòa nhà (D-043).</summary>
    Task<Conversation?> FindOpenSupportAsync(long requesterParticipantId, CancellationToken ct);

    void Add(Conversation conversation);

    /// <summary>Danh sách hội thoại theo góc nhìn người xem (người dùng hoặc "Hộp thư của tôi" của admin), keyset (LastMessageAt, Id).</summary>
    Task<IReadOnlyList<ConversationListItemDto>> GetListAsync(ConversationListQuery query, CancellationToken ct);

    /// <param name="fullPhone">Trả số điện thoại của người cùng hội thoại (admin luôn; người dùng khi mở gói). false → không trả số nào, kể cả số che.</param>
    Task<ConversationListItemDto?> GetItemAsync(Guid conversationId, long viewerParticipantId, bool viewerIsAdmin, bool fullPhone, CancellationToken ct);

    Task<IReadOnlyList<MemberReadStateDto>> GetReadStatesAsync(Guid conversationId, CancellationToken ct);

    /// <summary>Id các hội thoại participant là thành viên (join group SignalR khi kết nối).</summary>
    Task<IReadOnlyList<Guid>> GetIdsByParticipantAsync(long participantId, CancellationToken ct);

    /// <summary>Admin giám sát (chỉ đọc) các hội thoại giữa người dùng.</summary>
    Task<IReadOnlyList<ConversationListItemDto>> GetMonitorListAsync(MonitorQuery query, CancellationToken ct);

    Task<MonitorCountsDto> GetAdminCountsAsync(long adminParticipantId, CancellationToken ct);
}

public sealed class ConversationRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IConversationRepository
{
    private const string HiddenPreview = "Tin nhắn đã bị ẩn";
    private const string DeletedPreview = "Tin nhắn đã bị thu hồi";

    /// <summary>
    /// Tối đa 2 thành viên khác người xem (@Viewer; giám sát truyền 0), xếp: không phải admin trước,
    /// rồi theo AppType tăng dần (Customer → Broker → Host) → Cp1/Cp2 ổn định cho cặp "1-2", "2-3".
    /// </summary>
    private const string CounterpartApply = """
        OUTER APPLY (
            SELECT MAX(CASE WHEN x.rn = 1 THEN x.Id END)          AS Cp1Id,
                   MAX(CASE WHEN x.rn = 1 THEN x.UserId END)      AS Cp1UserId,
                   MAX(CASE WHEN x.rn = 1 THEN x.DisplayName END) AS Cp1Name,
                   MAX(CASE WHEN x.rn = 1 THEN x.AvatarUrl END)   AS Cp1Avatar,
                   MAX(CASE WHEN x.rn = 1 THEN x.AppTypeId END)     AS Cp1AppType,
                   MAX(CASE WHEN x.rn = 1 THEN x.PhoneMasked END) AS Cp1Phone,
                   MAX(CASE WHEN x.rn = 1 THEN x.Phone END)       AS Cp1PhoneFull,
                   MAX(CASE WHEN x.rn = 2 THEN x.Id END)          AS Cp2Id,
                   MAX(CASE WHEN x.rn = 2 THEN x.UserId END)      AS Cp2UserId,
                   MAX(CASE WHEN x.rn = 2 THEN x.DisplayName END) AS Cp2Name,
                   MAX(CASE WHEN x.rn = 2 THEN x.AvatarUrl END)   AS Cp2Avatar,
                   MAX(CASE WHEN x.rn = 2 THEN x.AppTypeId END)     AS Cp2AppType,
                   MAX(CASE WHEN x.rn = 2 THEN x.PhoneMasked END) AS Cp2Phone,
                   MAX(CASE WHEN x.rn = 2 THEN x.Phone END)       AS Cp2PhoneFull
            FROM (
                SELECT op.Id, op.UserId, op.DisplayName, op.AvatarUrl, op.AppTypeId, op.PhoneMasked, op.Phone,
                       ROW_NUMBER() OVER (ORDER BY CASE WHEN op.AppTypeId = 4 THEN 1 ELSE 0 END, op.AppTypeId, op.Id) AS rn
                FROM dbo.ConversationMembers om
                JOIN dbo.ChatParticipants op ON op.Id = om.ParticipantId
                WHERE om.ConversationId = c.Id AND om.ParticipantId <> @Viewer
            ) x
            WHERE x.rn <= 2
        ) cp
        """;

    /// <summary>
    /// Chưa đọc của hội thoại "của chung đội admin" mà admin đang xem CHƯA là thành viên:
    /// số tin (đang hiển thị) của người dùng sau tin gần nhất của bất kỳ admin nào.
    /// Range scan NGƯỢC trên CIX (ConversationId, Id), dừng ở tin admin gần nhất.
    /// </summary>
    private const string SupportUnreadApply = """
        OUTER APPLY (
            SELECT COUNT(*) AS Unread
            FROM dbo.Messages um
            JOIN dbo.ChatParticipants up ON up.Id = um.SenderParticipantId
            WHERE um.ConversationId = c.Id
              AND um.StatusId = 1
              AND up.AppTypeId <> 4
              AND um.Id > ISNULL((SELECT TOP (1) r.Id
                                  FROM dbo.Messages r
                                  JOIN dbo.ChatParticipants rp ON rp.Id = r.SenderParticipantId
                                  WHERE r.ConversationId = c.Id AND rp.AppTypeId = 4
                                  ORDER BY r.Id DESC), 0)
        ) su
        """;

    /// <summary>
    /// Nhánh thêm của hộp thư admin (admin chưa là thành viên): mọi Support (chưa ai nhận, của tôi, của người khác — D-046)
    /// + Direct của chung đội admin.
    /// </summary>
    private const string AdminInboxExtraScope = """

            UNION ALL
            SELECT c.Id, NULL, CAST(0 AS bit)
            FROM dbo.Conversations c
            WHERE c.TypeId = 2
              AND NOT EXISTS (SELECT 1 FROM dbo.ConversationMembers x WHERE x.ConversationId = c.Id AND x.ParticipantId = @Viewer)
            UNION ALL
            SELECT c.Id, NULL, CAST(0 AS bit)
            FROM dbo.Conversations c
            WHERE c.TypeId = 1
              AND c.AssignedAdminParticipantId IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM dbo.ConversationMembers x WHERE x.ConversationId = c.Id AND x.ParticipantId = @Viewer)
        """;

    /// <summary>
    /// Hỗ trợ đang do admin khác xử lý: không tính chưa đọc cho người xem (người đó lo) — chỉ hiện để biết và nhận thay (D-046).
    /// Giữ đồng bộ với điều kiện cùng nội dung trong <see cref="GetAdminCountsAsync"/> và <see cref="GetItemAsync"/>.
    /// </summary>
    private const string OthersSupportNoUnread =
        "WHEN c.TypeId = 2 AND c.AssignedAdminParticipantId IS NOT NULL AND c.AssignedAdminParticipantId <> @Viewer THEN 0";

    private const string ConversationColumns = """
        c.Id, c.TypeId, c.StatusId, c.ContextTypeId, c.ContextId, c.ContextTitle,
        c.LastMessageId, c.LastMessageAt, c.LastMessagePreview, c.IsFlagged, c.AssignedAdminParticipantId,
        (SELECT aa.DisplayName FROM dbo.ChatParticipants aa WHERE aa.Id = c.AssignedAdminParticipantId) AS AssignedAdminName,
        lm.SenderParticipantId AS LastSenderId, lm.StatusId AS LastMessageStatusId
        """;

    private const string LastMessageJoin = "LEFT JOIN dbo.Messages lm ON lm.ConversationId = c.Id AND lm.Id = c.LastMessageId";

    private const string KeysetCondition = """
        (q.LastMessageAt < @CursorAt OR (q.LastMessageAt = @CursorAt AND q.Id < @CursorId) OR q.LastMessageAt IS NULL)
        """;

    private const string KeywordCondition = """
        (q.ContextTitle LIKE @Kw ESCAPE '\' OR q.Cp1Name LIKE @Kw ESCAPE '\' OR q.Cp1Phone LIKE @Kw ESCAPE '\'
         OR q.Cp1UserId = @KwExact OR q.Cp2Name LIKE @Kw ESCAPE '\' OR q.Cp2Phone LIKE @Kw ESCAPE '\'
         OR (q.IsSupportView = 1 AND @SupportName LIKE @Kw ESCAPE '\'))
        """;

    private const string NoAdminMember = """
        NOT EXISTS (SELECT 1 FROM dbo.ConversationMembers am
                    JOIN dbo.ChatParticipants ap ON ap.Id = am.ParticipantId
                    WHERE am.ConversationId = c.Id AND ap.AppTypeId = 4)
        """;

    // ---- Phía ghi (EF Core) ------------------------------------------------------------------

    public Task<Conversation?> GetByIdAsync(Guid id, CancellationToken ct) =>
        Db.Conversations.Include(c => c.Members).FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Conversation?> FindByPairKeyAsync(string pairKey, CancellationToken ct) =>
        Db.Conversations.Include(c => c.Members).FirstOrDefaultAsync(c => c.PairKey == pairKey, ct);

    public Task<Conversation?> FindDirectByPairAsync(long participantA, long participantB, CancellationToken ct)
    {
        var key = PairKey.CreateForPair(participantA, participantB).Value;
        var prefix = PairKey.LegacyPrefix(participantA, participantB);
        return Db.Conversations
            .Include(c => c.Members)
            .Where(c => c.TypeId == ConversationType.Direct && (c.PairKey == key || c.PairKey!.StartsWith(prefix)))
            .OrderByDescending(c => c.PairKey == key)
            .ThenByDescending(c => c.LastMessageAt ?? c.CreatedDate)
            .FirstOrDefaultAsync(ct);
    }

    public Task<Conversation?> FindOpenSupportAsync(long requesterParticipantId, CancellationToken ct) =>
        Db.Conversations
            .Include(c => c.Members)
            .Where(c => c.TypeId == ConversationType.Support
                && c.CreatedByParticipantId == requesterParticipantId
                && c.StatusId != ConversationStatus.Locked)
            .OrderByDescending(c => c.LastMessageAt ?? c.CreatedDate)
            .ThenByDescending(c => c.CreatedDate)
            .FirstOrDefaultAsync(ct);

    public void Add(Conversation conversation) => Db.Conversations.Add(conversation);

    // ---- Phía đọc (Dapper) -------------------------------------------------------------------

    public async Task<IReadOnlyList<ConversationListItemDto>> GetListAsync(ConversationListQuery query, CancellationToken ct)
    {
        var admin = query.IsAdminInbox;
        var sql = new StringBuilder();
        sql.Append("""
            WITH Scope AS (
                SELECT me.ConversationId, me.UnreadCount, CAST(1 AS bit) AS IsMember
                FROM dbo.ConversationMembers me
                WHERE me.ParticipantId = @Viewer AND me.IsArchived = 0
            """);
        if (admin)
        {
            sql.Append(AdminInboxExtraScope);
        }

        sql.Append("""

            ), Q AS (
            """).Append("\n    SELECT ").Append(ConversationColumns).Append(',');
        sql.Append(admin
            ? "\n        CASE WHEN s.IsMember = 1 THEN s.UnreadCount " + OthersSupportNoUnread + " ELSE su.Unread END AS UnreadCount,"
            : "\n        s.UnreadCount AS UnreadCount,");
        sql.Append("\n        s.IsMember, cp.*,");
        sql.Append(admin
            ? "\n        CAST(0 AS bit) AS IsSupportView"
            : "\n        CAST(CASE WHEN c.TypeId = 2 OR cp.Cp1AppType = 4 THEN 1 ELSE 0 END AS bit) AS IsSupportView");
        sql.Append("\n    FROM Scope s\n    JOIN dbo.Conversations c ON c.Id = s.ConversationId\n    ").Append(LastMessageJoin).Append('\n');
        sql.Append(CounterpartApply).Append('\n');
        if (admin)
        {
            sql.Append(SupportUnreadApply).Append('\n');
        }

        sql.Append(")\nSELECT TOP (@Limit) * FROM Q q\nWHERE 1 = 1");
        AppendKeyset(sql, query.CursorLastMessageAt, query.CursorId);

        if (admin)
        {
            AppendAssignment(sql, query.Assignment);
        }

        switch (query.Filter)
        {
            case ConversationFilter.Unread:
                sql.Append("\n  AND q.UnreadCount > 0");
                break;
            case ConversationFilter.Support:
                sql.Append(admin ? "\n  AND q.TypeId = 2" : "\n  AND q.IsSupportView = 1");
                break;
            default:
                break;
        }

        if (query.Role is not null)
        {
            sql.Append("\n  AND q.Cp1AppType = @Role");
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            sql.Append("\n  AND ").Append(KeywordCondition);
        }

        sql.Append("\nORDER BY q.LastMessageAt DESC, q.Id DESC;");

        var parameters = new DynamicParameters();
        parameters.Add("Viewer", query.ParticipantId, DbType.Int64);
        parameters.Add("Limit", Math.Clamp(query.Limit, 1, 201), DbType.Int32);
        AddConversationFilters(parameters, query.CursorLastMessageAt, query.CursorId, query.Keyword);
        if (query.Role is { } role)
        {
            parameters.Add("Role", (byte)role, DbType.Byte);
        }

        var rows = await QueryAsync<ConversationRow>(sql.ToString(), parameters, ct);
        return rows.Select(r => ToDto(r, query.ParticipantId, admin, admin || query.FullPhone)).ToList();
    }

    public async Task<ConversationListItemDto?> GetItemAsync(Guid conversationId, long viewerParticipantId, bool viewerIsAdmin, bool fullPhone, CancellationToken ct)
    {
        var sql = new StringBuilder("SELECT ").Append(ConversationColumns).Append(',');
        sql.Append("""

            CASE WHEN me.ParticipantId IS NOT NULL THEN me.UnreadCount
                 WHEN @ViewerIsAdmin = 1 AND c.TypeId = 2 AND c.AssignedAdminParticipantId IS NOT NULL AND c.AssignedAdminParticipantId <> @Viewer THEN 0
                 WHEN @ViewerIsAdmin = 1 AND (c.TypeId = 2 OR (c.TypeId = 1 AND c.AssignedAdminParticipantId IS NOT NULL)) THEN su.Unread
                 ELSE 0 END AS UnreadCount,
            CAST(CASE WHEN me.ParticipantId IS NULL THEN 0 ELSE 1 END AS bit) AS IsMember,
            cp.*
        FROM dbo.Conversations c
        LEFT JOIN dbo.ConversationMembers me ON me.ConversationId = c.Id AND me.ParticipantId = @Viewer

        """).Append(LastMessageJoin).Append('\n');
        sql.Append(CounterpartApply).Append('\n').Append(SupportUnreadApply);
        sql.Append("\nWHERE c.Id = @Id;");

        var parameters = new DynamicParameters();
        parameters.Add("Id", conversationId, DbType.Guid);
        parameters.Add("Viewer", viewerParticipantId, DbType.Int64);
        parameters.Add("ViewerIsAdmin", viewerIsAdmin, DbType.Boolean);

        var rows = await QueryAsync<ConversationRow>(sql.ToString(), parameters, ct);
        return rows.Count == 0 ? null : ToDto(rows[0], viewerParticipantId, viewerIsAdmin, viewerIsAdmin || fullPhone);
    }

    public async Task<IReadOnlyList<MemberReadStateDto>> GetReadStatesAsync(Guid conversationId, CancellationToken ct)
    {
        const string sql = """
            SELECT ParticipantId, LastReadMessageId
            FROM dbo.ConversationMembers
            WHERE ConversationId = @Id
            ORDER BY ParticipantId;
            """;
        var rows = await QueryAsync<(long ParticipantId, long LastReadMessageId)>(sql, new { Id = conversationId }, ct);
        return rows.Select(r => new MemberReadStateDto(r.ParticipantId, r.LastReadMessageId)).ToList();
    }

    public async Task<IReadOnlyList<Guid>> GetIdsByParticipantAsync(long participantId, CancellationToken ct)
    {
        const string sql = "SELECT ConversationId FROM dbo.ConversationMembers WHERE ParticipantId = @P;";
        return await QueryAsync<Guid>(sql, new { P = participantId }, ct);
    }

    public async Task<IReadOnlyList<ConversationListItemDto>> GetMonitorListAsync(MonitorQuery query, CancellationToken ct)
    {
        // Mọi hội thoại Direct giữa người dùng (Customer↔Broker, Broker↔Host); hội thoại có admin thuộc hộp thư.
        var sql = new StringBuilder("WITH Q AS (\n    SELECT ").Append(ConversationColumns).Append("""
            ,
                    0 AS UnreadCount, CAST(0 AS bit) AS IsMember, CAST(0 AS bit) AS IsSupportView, cp.*
                FROM dbo.Conversations c

            """).Append(LastMessageJoin).Append('\n').Append(CounterpartApply).Append("\n    WHERE c.TypeId = 1\n      AND ").Append(NoAdminMember);
        if (query.Flagged == true)
        {
            sql.Append("\n      AND c.IsFlagged = 1");
        }
        else if (query.Flagged == false)
        {
            sql.Append("\n      AND c.IsFlagged = 0");
        }

        sql.Append("\n)\nSELECT TOP (@Limit) * FROM Q q\nWHERE 1 = 1");
        AppendKeyset(sql, query.CursorLastMessageAt, query.CursorId);

        var parameters = new DynamicParameters();
        parameters.Add("Viewer", 0L, DbType.Int64);
        parameters.Add("Limit", Math.Clamp(query.Limit, 1, 201), DbType.Int32);
        AddConversationFilters(parameters, query.CursorLastMessageAt, query.CursorId, query.Keyword);

        if (TryParsePair(query.Pair, out var first, out var second))
        {
            sql.Append("\n  AND q.Cp1AppType = @PairA AND q.Cp2AppType = @PairB");
            parameters.Add("PairA", first, DbType.Byte);
            parameters.Add("PairB", second, DbType.Byte);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            sql.Append("\n  AND ").Append(KeywordCondition);
        }

        sql.Append("\nORDER BY q.LastMessageAt DESC, q.Id DESC;");

        var rows = await QueryAsync<ConversationRow>(sql.ToString(), parameters, ct);
        return rows.Select(r => ToDto(r, viewerParticipantId: 0, viewerIsAdmin: true, fullPhone: true)).ToList();
    }

    public async Task<MonitorCountsDto> GetAdminCountsAsync(long adminParticipantId, CancellationToken ct)
    {
        // Cùng phạm vi với GetListAsync(IsAdminInbox) để badge khớp danh sách.
        var sql = """
            WITH Scope AS (
                SELECT me.ConversationId, me.UnreadCount, CAST(1 AS bit) AS IsMember
                FROM dbo.ConversationMembers me
                WHERE me.ParticipantId = @Viewer AND me.IsArchived = 0
            """ + AdminInboxExtraScope + """

            ), Inbox AS (
                SELECT CASE WHEN s.IsMember = 1 THEN s.UnreadCount
                            WHEN c.TypeId = 2 AND c.AssignedAdminParticipantId IS NOT NULL AND c.AssignedAdminParticipantId <> @Viewer THEN 0
                            ELSE su.Unread END AS Unread
                FROM Scope s
                JOIN dbo.Conversations c ON c.Id = s.ConversationId

            """ + SupportUnreadApply + """

            )
            SELECT
                (SELECT COUNT(*) FROM Inbox) AS MyInbox,
                (SELECT COUNT(*) FROM Inbox WHERE Unread > 0) AS MyInboxUnread,
                (SELECT COUNT(*) FROM dbo.Conversations c
                  WHERE c.TypeId = 1
                    AND

            """ + NoAdminMember + """
            ) AS Monitored,
                (SELECT COUNT(*) FROM dbo.Conversations WHERE IsFlagged = 1) AS Flagged,
                (SELECT COUNT(*) FROM dbo.MessageReports WHERE StatusId = 1) AS OpenReports;
            """;
        var rows = await QueryAsync<CountsRow>(sql, new { Viewer = adminParticipantId }, ct);
        var r = rows[0];
        return new MonitorCountsDto(r.MyInbox, r.MyInboxUnread, r.Monitored, r.Flagged, r.OpenReports);
    }

    // ---- Ánh xạ ------------------------------------------------------------------------------

    private static void AppendAssignment(StringBuilder sql, AdminAssignment assignment)
    {
        switch (assignment)
        {
            case AdminAssignment.Unassigned:
                sql.Append("\n  AND q.TypeId = 2 AND q.AssignedAdminParticipantId IS NULL");
                break;
            case AdminAssignment.Mine:
                sql.Append("\n  AND q.AssignedAdminParticipantId = @Viewer");
                break;
            case AdminAssignment.Others:
                sql.Append("\n  AND q.AssignedAdminParticipantId IS NOT NULL AND q.AssignedAdminParticipantId <> @Viewer");
                break;
            default:
                break;
        }
    }

    /// <summary>Người đang xử lý theo góc nhìn admin đang xem (D-046).</summary>
    private static string? AssignmentOf(ConversationRow r, long viewerParticipantId)
    {
        if (r.AssignedAdminParticipantId is { } assigned)
        {
            return assigned == viewerParticipantId ? "mine" : "others";
        }

        return r.TypeId == ConversationType.Support ? "unassigned" : null;
    }

    private static ConversationListItemDto ToDto(ConversationRow r, long viewerParticipantId, bool viewerIsAdmin, bool fullPhone)
    {
        // Số điện thoại đầy đủ cho admin / môi giới / chủ nhà; khách chỉ thấy số đã che.
        // D-052: người không được xem số (người dùng, khi chưa mở gói) KHÔNG nhận số nào — kể cả số đã che.
        var cp1 = ToCounterpart(r.Cp1Id, r.Cp1UserId, r.Cp1Name, r.Cp1Avatar, r.Cp1AppType, fullPhone ? r.Cp1Phone : null, fullPhone ? r.Cp1PhoneFull : null);
        var cp2 = ToCounterpart(r.Cp2Id, r.Cp2UserId, r.Cp2Name, r.Cp2Avatar, r.Cp2AppType, fullPhone ? r.Cp2Phone : null, fullPhone ? r.Cp2PhoneFull : null);

        CounterpartDto counterpart;
        CounterpartDto? secondParty = null;
        if (!viewerIsAdmin)
        {
            // Người dùng: đội hỗ trợ luôn hiện là "Phòng Tốt Hỗ trợ" (participantId 0), không lộ tên nhân viên.
            counterpart = r.TypeId == ConversationType.Support || cp1 is null || cp1.AppTypeId == AppType.Admin
                ? CounterpartDto.Support
                : cp1;
        }
        else if (r.IsMember || r.TypeId == ConversationType.Support || r.AssignedAdminParticipantId is not null)
        {
            counterpart = cp1 is { AppTypeId: not AppType.Admin } ? cp1 : CounterpartDto.Support;
        }
        else
        {
            // Admin giám sát hội thoại giữa hai người dùng: hiển thị cả hai bên.
            counterpart = cp1 ?? CounterpartDto.Support;
            secondParty = cp2;
        }

        return new ConversationListItemDto
        {
            Id = r.Id,
            TypeId = r.TypeId,
            StatusId = r.StatusId,
            ContextTypeId = r.ContextTypeId,
            ContextId = r.ContextId,
            ContextTitle = r.ContextTitle,
            LastMessageId = r.LastMessageId,
            LastMessageAt = AsUtc(r.LastMessageAt),
            LastMessagePreview = PreviewFor(r, viewerIsAdmin),
            LastMessageIsMine = viewerParticipantId > 0 && r.LastSenderId == viewerParticipantId,
            UnreadCount = Math.Max(0, r.UnreadCount),
            IsFlagged = r.IsFlagged,
            AssignedAdminParticipantId = r.AssignedAdminParticipantId,
            Assignment = viewerIsAdmin ? AssignmentOf(r, viewerParticipantId) : null,
            AssignedAdminName = viewerIsAdmin ? r.AssignedAdminName : null,
            Counterpart = counterpart,
            SecondParty = secondParty,
        };
    }

    /// <summary>Quyết định #19: người dùng không thấy nội dung cũ của tin cuối đã bị ẩn/thu hồi. Admin vẫn thấy.</summary>
    private static string? PreviewFor(ConversationRow r, bool viewerIsAdmin) => (viewerIsAdmin, r.LastMessageStatusId) switch
    {
        (false, MessageStatus.HiddenByAdmin) => HiddenPreview,
        (false, MessageStatus.DeletedBySender) => DeletedPreview,
        _ => r.LastMessagePreview,
    };

    private static CounterpartDto? ToCounterpart(long? id, string? userId, string? name, string? avatar, AppType? appType, string? phone, string? phoneFull) =>
        id is null || appType is null
            ? null
            : new CounterpartDto(id.Value, name ?? string.Empty, avatar, appType.Value, phone) { UserId = userId, Phone = phoneFull };

    private static void AppendKeyset(StringBuilder sql, DateTime? cursorAt, Guid? cursorId)
    {
        if (cursorAt is not null && cursorId is not null)
        {
            sql.Append("\n  AND ").Append(KeysetCondition);
        }
    }

    /// <summary>"1-2" → (1, 2) đã sắp tăng dần; chỉ nhận AppType 1..3.</summary>
    internal static bool TryParsePair(string? pair, out byte first, out byte second)
    {
        first = 0;
        second = 0;
        if (string.IsNullOrWhiteSpace(pair))
        {
            return false;
        }

        var parts = pair.Split('-', StringSplitOptions.TrimEntries);
        if (parts.Length != 2
            || !byte.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var a)
            || !byte.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var b)
            || a is < 1 or > 3
            || b is < 1 or > 3)
        {
            return false;
        }

        first = Math.Min(a, b);
        second = Math.Max(a, b);
        return true;
    }
}
