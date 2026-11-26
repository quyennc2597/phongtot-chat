using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using PhongTot.Chat.Api.Auth;
using PhongTot.Chat.Api.Hubs;
using PhongTot.Chat.Repository.Models;
using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.Api.Realtime;

/// <summary>Tên group và sự kiện SignalR (hợp đồng với client — PROMPT mục 9).</summary>
public static class ChatGroups
{
    public static string Conversation(Guid conversationId) => $"conv:{conversationId:D}";

    public static string User(long participantId) => $"user:{participantId}";

    /// <summary>Mọi kết nối của admin (hộp thư chung — H-03).</summary>
    public const string Admins = "admins";
}

public static class ChatEvents
{
    public const string Message = "message";
    public const string MessageUpdated = "messageUpdated";
    public const string Read = "read";
    public const string Typing = "typing";
    public const string ConversationUpdated = "conversationUpdated";
    public const string Presence = "presence";
    public const string ForceLogout = "forceLogout";
}

public sealed record ReadEvent(Guid ConversationId, long ParticipantId, long LastMessageId);

public sealed record ConversationUpdatedEvent(Guid ConversationId);

public sealed record TypingEvent(Guid ConversationId, long ParticipantId, string DisplayName);

public sealed record PresenceEvent(long ParticipantId, bool IsOnline);

public sealed record ForceLogoutEvent(string Reason);

/// <summary>
/// ConnectionId đang mở của mỗi participant (một máy chủ). Dùng để thêm kết nối vào group conv:* khi hội thoại mới được tạo.
/// Mở rộng nhiều máy: Redis backplane không chia sẻ registry này → thay bằng cài đặt dùng Redis.
/// </summary>
public sealed class ConnectionRegistry
{
    private readonly ConcurrentDictionary<long, ConcurrentDictionary<string, HubCallerContext>> _connections = new();

    public void Add(long participantId, HubCallerContext context) =>
        _connections.GetOrAdd(participantId, _ => new ConcurrentDictionary<string, HubCallerContext>(StringComparer.Ordinal))[context.ConnectionId] = context;

    public void Remove(long participantId, string connectionId)
    {
        if (_connections.TryGetValue(participantId, out var set))
        {
            set.TryRemove(connectionId, out _);
            if (set.IsEmpty)
            {
                _connections.TryRemove(new KeyValuePair<long, ConcurrentDictionary<string, HubCallerContext>>(participantId, set));
            }
        }
    }

    public IReadOnlyList<string> Get(long participantId) =>
        _connections.TryGetValue(participantId, out var set) ? set.Keys.ToList() : [];

    /// <summary>Ngắt mọi kết nối của participant phía server (cấm / forceLogout — S-02).</summary>
    public void AbortAll(long participantId)
    {
        if (_connections.TryGetValue(participantId, out var set))
        {
            foreach (var context in set.Values)
            {
                context.Abort();
            }
        }
    }
}

/// <summary>IRealtimeNotifier bằng SignalR. Gọi SAU khi commit DB.</summary>
public sealed class SignalRNotifier(IHubContext<ChatHub> hub, ConnectionRegistry registry, IMemoryCache cache) : IRealtimeNotifier
{
    public Task MessageCreatedAsync(MessageDto message, CancellationToken ct) =>
        hub.Clients.Group(ChatGroups.Conversation(message.ConversationId)).SendAsync(ChatEvents.Message, message, ct);

    public Task MessageUpdatedAsync(MessageDto message, CancellationToken ct) =>
        hub.Clients.Group(ChatGroups.Conversation(message.ConversationId)).SendAsync(ChatEvents.MessageUpdated, message, ct);

    public Task ReadAsync(Guid conversationId, long participantId, long lastMessageId, CancellationToken ct) =>
        hub.Clients.Group(ChatGroups.Conversation(conversationId)).SendAsync(ChatEvents.Read, new ReadEvent(conversationId, participantId, lastMessageId), ct);

    public Task ConversationUpdatedAsync(Guid conversationId, IReadOnlyCollection<long> participantIds, CancellationToken ct)
    {
        if (participantIds.Count == 0)
        {
            return Task.CompletedTask;
        }

        var groups = participantIds.Distinct().Select(ChatGroups.User).ToList();
        return hub.Clients.Groups(groups).SendAsync(ChatEvents.ConversationUpdated, new ConversationUpdatedEvent(conversationId), ct);
    }

    public async Task JoinConversationAsync(Guid conversationId, IReadOnlyCollection<long> participantIds, CancellationToken ct)
    {
        var group = ChatGroups.Conversation(conversationId);
        foreach (var connectionId in participantIds.Distinct().SelectMany(registry.Get))
        {
            await hub.Groups.AddToGroupAsync(connectionId, group, ct);
        }
    }

    public async Task ForceLogoutAsync(long participantId, string reason, CancellationToken ct)
    {
        ActorResolver.Evict(cache, participantId);
        await hub.Clients.Group(ChatGroups.User(participantId)).SendAsync(ChatEvents.ForceLogout, new ForceLogoutEvent(reason), ct);
        registry.AbortAll(participantId);
    }

    public Task TypingAsync(Guid conversationId, long participantId, string displayName, CancellationToken ct) =>
        hub.Clients.GroupExcept(ChatGroups.Conversation(conversationId), registry.Get(participantId))
            .SendAsync(ChatEvents.Typing, new TypingEvent(conversationId, participantId, displayName), ct);

    public Task AdminInboxUpdatedAsync(Guid conversationId, CancellationToken ct) =>
        hub.Clients.Group(ChatGroups.Admins).SendAsync(ChatEvents.ConversationUpdated, new ConversationUpdatedEvent(conversationId), ct);
}
