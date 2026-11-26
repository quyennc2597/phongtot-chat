using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Messages;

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

/// <summary>Tổng số tin chưa đọc (badge app native).</summary>
public sealed record GetUnreadCountQuery;

public sealed record UnreadCountDto(int Count);

public sealed partial class MessageService
{
    public async Task<Result<UnreadCountDto>> GetUnreadCountAsync(Actor actor, GetUnreadCountQuery query, CancellationToken ct) =>
        new UnreadCountDto(await messages.GetTotalUnreadAsync(actor.ParticipantId, ct));
}
