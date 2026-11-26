using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.Service.Messages;

/// <summary>Phân trang keyset: WHERE ConversationId=@c AND Id &lt; @before ORDER BY Id DESC. Cấm OFFSET.</summary>
public sealed record GetMessagesQuery(Guid ConversationId, long? Before, int Limit = 30);

public sealed record MessagePage(IReadOnlyList<MessageDto> Items, long? NextBefore);

public sealed partial class MessageService
{
    public async Task<Result<MessagePage>> GetMessagesAsync(Actor actor, GetMessagesQuery query, CancellationToken ct)
    {
        var limit = Math.Clamp(query.Limit, 1, MaxLimit);
        var conversation = await conversations.GetByIdAsync(query.ConversationId, ct);
        if (conversation is null || !ChatPolicy.CanRead(actor, conversation))
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        await monitor.RecordIfMonitoringAsync(actor, conversation, "messages", ct);
        var items = await messages.GetPageAsync(query.ConversationId, query.Before, limit + 1, actor.IsAdmin, ct);
        var page = items.Take(limit).Select(m => m.Redact(actor.IsAdmin)).ToList();
        var next = items.Count > limit ? page[^1].Id : (long?)null;
        return new MessagePage(page, next);
    }
}
