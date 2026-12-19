using System.Data;
using Dapper;
using Hdy.Common;
using Hdy.Common.Enums;
using Hdy.Domain.Context;
using Hdy.Domain.Entities;
using Hdy.Dto.Models;
using Microsoft.EntityFrameworkCore;

namespace Hdy.Repository.Repositories;

/// <summary>Tin nhắn (bảng lớn nhất, clustered theo (ConversationId, Id)).</summary>
public interface IMessageRepository
{
    Task<Message?> FindByIdAsync(long id, CancellationToken ct);

    Task<Message?> FindByClientIdAsync(Guid conversationId, Guid clientMsgId, CancellationToken ct);

    /// <summary>Số tin của người khác (đang hiển thị) có Id &gt; <paramref name="afterMessageId"/>.</summary>
    Task<int> CountUnreadAfterAsync(Guid conversationId, long participantId, long afterMessageId, CancellationToken ct);

    void Add(Message message);

    /// <summary>Keyset: WHERE ConversationId=@C AND Id &lt; @Before ORDER BY Id DESC. Cấm OFFSET.</summary>
    Task<IReadOnlyList<MessageDto>> GetPageAsync(Guid conversationId, long? beforeMessageId, int limit, bool includeModeration, CancellationToken ct);

    /// <summary>Tin có Id &gt; sinceMessageId trong mọi hội thoại của participant (đồng bộ sau kết nối lại).</summary>
    Task<IReadOnlyList<MessageDto>> GetSinceAsync(long participantId, long sinceMessageId, int limit, CancellationToken ct);

    Task<MessageDto?> GetDtoAsync(long messageId, bool includeModeration, CancellationToken ct);

    /// <summary>Tổng chưa đọc của participant (badge app native) — luồng cũ <c>/api/unread-count</c>, đếm đủ.</summary>
    Task<int> GetTotalUnreadAsync(long participantId, CancellationToken ct);

    /// <summary>Tổng chưa đọc, dừng đếm khi đạt <paramref name="cap"/> — <c>/api/messages/unread-total</c>.</summary>
    Task<int> GetTotalUnreadAsync(long participantId, int cap, CancellationToken ct);

    /// <summary>
    /// Như trên cho NHIỀU participant trong một truy vấn (badge của push). Người không có tin chưa đọc không có trong kết quả.
    /// </summary>
    Task<IReadOnlyDictionary<long, int>> GetTotalUnreadAsync(IReadOnlyCollection<long> participantIds, int cap, CancellationToken ct);
}

public sealed class MessageRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IMessageRepository
{
    private const string MessageSelect = """
        SELECT TOP (@Limit) m.Id, m.ConversationId, m.ClientMsgId, m.SenderParticipantId,
               p.DisplayName AS SenderName, p.AppTypeId AS SenderAppTypeId,
               m.TypeId, m.Content, m.Payload, m.StatusId, m.FlagReason, m.CreatedDate AS CreatedAt,
               r.Id AS ReplyId, rp.DisplayName AS ReplySenderName, rp.AppTypeId AS ReplySenderAppTypeId,
               r.TypeId AS ReplyTypeId, LEFT(r.Content, 200) AS ReplyContent, r.StatusId AS ReplyStatusId
        """;

    public Task<Message?> FindByIdAsync(long id, CancellationToken ct) =>
        Db.Messages.FirstOrDefaultAsync(m => m.Id == id, ct);

    public Task<Message?> FindByClientIdAsync(Guid conversationId, Guid clientMsgId, CancellationToken ct) =>
        Db.Messages.FirstOrDefaultAsync(m => m.ConversationId == conversationId && m.ClientMsgId == clientMsgId, ct);

    public Task<int> CountUnreadAfterAsync(Guid conversationId, long participantId, long afterMessageId, CancellationToken ct) =>
        Db.Messages.CountAsync(
            m => m.ConversationId == conversationId
                && m.Id > afterMessageId
                && m.StatusId == MessageStatus.Sent
                && (m.SenderParticipantId == null || m.SenderParticipantId != participantId),
            ct);

    public void Add(Message message) => Db.Messages.Add(message);

    public async Task<IReadOnlyList<MessageDto>> GetPageAsync(Guid conversationId, long? beforeMessageId, int limit, bool includeModeration, CancellationToken ct)
    {
        // Range scan ngược trên CIX_Messages_Conv_Id.
        var sql = MessageSelect + """

            FROM dbo.Messages m
            LEFT JOIN dbo.ChatParticipants p ON p.Id = m.SenderParticipantId
            LEFT JOIN dbo.Messages r ON r.ConversationId = m.ConversationId AND r.Id = m.ReplyToMessageId
            LEFT JOIN dbo.ChatParticipants rp ON rp.Id = r.SenderParticipantId
            WHERE m.ConversationId = @C
            """ + (beforeMessageId is null ? string.Empty : " AND m.Id < @Before") + """

            ORDER BY m.Id DESC
            OPTION (FAST 30);
            """;
        var parameters = new DynamicParameters();
        parameters.Add("C", conversationId, DbType.Guid);
        parameters.Add("Before", beforeMessageId ?? 0, DbType.Int64);
        parameters.Add("Limit", Math.Clamp(limit, 1, 501), DbType.Int32);

        var rows = await QueryAsync<MessageRow>(sql, parameters, ct);
        return rows.Select(r => ToDto(r, includeModeration)).ToList();
    }

    public async Task<IReadOnlyList<MessageDto>> GetSinceAsync(long participantId, long sinceMessageId, int limit, CancellationToken ct)
    {
        // Mỗi hội thoại của tôi: seek (ConversationId, Id > @Since) trên CIX → gộp, sắp theo Id.
        var sql = MessageSelect + """

            FROM dbo.ConversationMembers cm
            JOIN dbo.Messages m ON m.ConversationId = cm.ConversationId AND m.Id > @Since
            LEFT JOIN dbo.ChatParticipants p ON p.Id = m.SenderParticipantId
            LEFT JOIN dbo.Messages r ON r.ConversationId = m.ConversationId AND r.Id = m.ReplyToMessageId
            LEFT JOIN dbo.ChatParticipants rp ON rp.Id = r.SenderParticipantId
            WHERE cm.ParticipantId = @P
            ORDER BY m.Id;
            """;
        var parameters = new DynamicParameters();
        parameters.Add("P", participantId, DbType.Int64);
        parameters.Add("Since", sinceMessageId, DbType.Int64);
        parameters.Add("Limit", Math.Clamp(limit, 1, 1001), DbType.Int32);

        var rows = await QueryAsync<MessageRow>(sql, parameters, ct);
        return rows.Select(r => ToDto(r, includeModeration: false)).ToList();
    }

    public async Task<MessageDto?> GetDtoAsync(long messageId, bool includeModeration, CancellationToken ct)
    {
        var sql = MessageSelect + """

            FROM dbo.Messages m
            LEFT JOIN dbo.ChatParticipants p ON p.Id = m.SenderParticipantId
            LEFT JOIN dbo.Messages r ON r.ConversationId = m.ConversationId AND r.Id = m.ReplyToMessageId
            LEFT JOIN dbo.ChatParticipants rp ON rp.Id = r.SenderParticipantId
            WHERE m.Id = @Id;
            """;
        var rows = await QueryAsync<MessageRow>(sql, new { Id = messageId, Limit = 1 }, ct);
        return rows.Count == 0 ? null : ToDto(rows[0], includeModeration);
    }

    public async Task<int> GetTotalUnreadAsync(long participantId, CancellationToken ct)
    {
        const string sql = """
            SELECT ISNULL(SUM(CAST(UnreadCount AS bigint)), 0)
            FROM dbo.ConversationMembers
            WHERE ParticipantId = @P AND UnreadCount > 0;
            """;
        var total = await ScalarAsync<long>(sql, new { P = participantId }, ct);
        return (int)Math.Min(total, int.MaxValue);
    }

    public async Task<int> GetTotalUnreadAsync(long participantId, int cap, CancellationToken ct)
    {
        // Chỉ đếm tới @Cap (99): đọc tối đa @Cap hội thoại còn chưa đọc (seek trên IX_Members_Participant),
        // mỗi hội thoại góp tối đa @Cap → không cộng hết khi tài khoản có rất nhiều tin.
        const string sql = """
            SELECT ISNULL(SUM(t.N), 0)
            FROM (
                SELECT TOP (@Cap) CASE WHEN UnreadCount > @Cap THEN @Cap ELSE UnreadCount END AS N
                FROM dbo.ConversationMembers
                WHERE ParticipantId = @P AND UnreadCount > 0
            ) t;
            """;
        var total = await ScalarAsync<int>(sql, new { P = participantId, Cap = cap }, ct);
        return Math.Min(total, cap);
    }

    public async Task<IReadOnlyDictionary<long, int>> GetTotalUnreadAsync(IReadOnlyCollection<long> participantIds, int cap, CancellationToken ct)
    {
        if (participantIds.Count == 0)
        {
            return new Dictionary<long, int>();
        }

        // Dùng bộ đếm có sẵn UnreadCount, không đếm bảng Messages. Mỗi người: seek trên IX_Members_Participant (index phủ),
        // dừng sau @Cap hội thoại còn chưa đọc, mỗi hội thoại góp tối đa @Cap.
        const string sql = """
            SELECT p.Id AS ParticipantId, u.Total
            FROM dbo.ChatParticipants p
            CROSS APPLY (
                SELECT SUM(t.N) AS Total
                FROM (
                    SELECT TOP (@Cap) CASE WHEN m.UnreadCount > @Cap THEN @Cap ELSE m.UnreadCount END AS N
                    FROM dbo.ConversationMembers m
                    WHERE m.ParticipantId = p.Id AND m.UnreadCount > 0
                ) t
            ) u
            WHERE p.Id IN @Ids AND u.Total > 0;
            """;
        var rows = await QueryAsync<(long ParticipantId, int Total)>(sql, new { Ids = participantIds.Distinct().ToArray(), Cap = cap }, ct);
        return rows.ToDictionary(r => r.ParticipantId, r => Math.Min(r.Total, cap));
    }

    private static MessageDto ToDto(MessageRow r, bool includeModeration)
    {
        var fromSupport = r.SenderAppTypeId == AppType.Admin;
        return new MessageDto
        {
            Id = r.Id,
            ConversationId = r.ConversationId,
            ClientMsgId = r.ClientMsgId,
            SenderParticipantId = r.SenderParticipantId,
            SenderDisplayName = fromSupport ? SupportIdentity.DisplayName : r.SenderName,
            SenderStaffName = fromSupport ? r.SenderName : null,
            SenderAppTypeId = r.SenderAppTypeId,
            TypeId = r.TypeId,
            Content = r.Content,
            Payload = r.Payload,
            StatusId = r.StatusId,
            FlagReason = includeModeration ? r.FlagReason : null,
            CreatedAt = DbTime.FromDb(r.CreatedAt),
            ReplyTo = ToReply(r),
        };
    }

    /// <summary>Trích dẫn (LEFT JOIN r/rp trong SQL, seek CIX (ConversationId, Id) — luôn cùng hội thoại).</summary>
    private static MessageReplyDto? ToReply(MessageRow r)
    {
        if (r.ReplyId is not { } replyId || r.ReplyTypeId is not { } type)
        {
            return null;
        }

        var unavailable = r.ReplyStatusId is not MessageStatus.Sent;
        var sender = r.ReplySenderAppTypeId == AppType.Admin ? SupportIdentity.DisplayName : r.ReplySenderName;
        if (type == MessageType.System)
        {
            sender = "Hệ thống";
        }

        return new MessageReplyDto(replyId, sender, type, unavailable ? null : Message.PreviewOf(type, r.ReplyContent), unavailable);
    }
}
