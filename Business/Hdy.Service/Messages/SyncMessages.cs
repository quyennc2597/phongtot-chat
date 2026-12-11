using Hdy.Service.Common;

namespace Hdy.Service.Messages;

/// <summary>Đồng bộ sau khi kết nối lại: trả các tin có Id &gt; sinceMessageId trong mọi hội thoại của tôi (tối đa 500).</summary>
public sealed record SyncMessagesQuery(long SinceMessageId);

public sealed record SyncResult(IReadOnlyList<MessageDto> Messages, bool HasMore, long LastMessageId);

public sealed partial class MessageService
{
    public async Task<Result<SyncResult>> SyncAsync(Actor actor, SyncMessagesQuery query, CancellationToken ct)
    {
        if (query.SinceMessageId < 0)
        {
            return Error.Validation("validation", "sinceMessageId không hợp lệ.");
        }

        var items = await messages.GetSinceAsync(actor.ParticipantId, query.SinceMessageId, MaxSyncMessages + 1, ct);
        var page = items.Take(MaxSyncMessages).Select(m => m.Redact(includeModeration: false)).ToList();
        var last = page.Count > 0 ? page[^1].Id : query.SinceMessageId;
        return new SyncResult(page, items.Count > MaxSyncMessages, last);
    }
}

/// <summary>Tổng số tin chưa đọc (badge app native) — luồng cũ <c>GET /api/unread-count</c>, giữ nguyên.</summary>
public sealed record GetUnreadCountQuery;

public sealed record UnreadCountDto(int Count);

/// <summary>Kết quả <c>GET /api/messages/unread-total</c>.</summary>
/// <param name="Count">Số chưa đọc, tối đa <see cref="Cap"/> (99) — từ 99 trở lên đều trả 99.</param>
public sealed record UnreadTotalDto(int Count)
{
    /// <summary>Dừng đếm ở ngưỡng này, không đếm hết.</summary>
    public const int Cap = 99;
}

public sealed partial class MessageService
{
    public async Task<Result<UnreadCountDto>> GetUnreadCountAsync(Actor actor, GetUnreadCountQuery query, CancellationToken ct) =>
        new UnreadCountDto(await messages.GetTotalUnreadAsync(actor.ParticipantId, ct));

    /// <summary>
    /// Số chưa đọc của tài khoản ở MỘT vai trò chỉ định. Chỉ đọc: tài khoản chưa có trong chat ở vai trò đó → 0
    /// (không tạo participant). Gồm cả participant tạo hộ theo UserName (<c>un:…</c>) mà người dùng chưa đăng nhập chat.
    /// </summary>
    public async Task<Result<UnreadTotalDto>> GetUnreadCountForAsync(UnreadCountForQuery query, CancellationToken ct)
    {
        var participant = await participants.FindByUserAsync(query.UserId, query.App, ct);
        if (participant is null && !string.IsNullOrWhiteSpace(query.UserName))
        {
            participant = await participants.FindByUserAsync(ChatParticipant.PendingUserId(query.UserName), query.App, ct);
        }

        return participant is null
            ? new UnreadTotalDto(0)
            : new UnreadTotalDto(await messages.GetTotalUnreadAsync(participant.Id, UnreadTotalDto.Cap, ct));
    }
}

/// <summary>Số chưa đọc theo vai trò (<c>GET /api/messages/unread-total?role=</c>).</summary>
public sealed record UnreadCountForQuery(string UserId, string? UserName, AppType App);
