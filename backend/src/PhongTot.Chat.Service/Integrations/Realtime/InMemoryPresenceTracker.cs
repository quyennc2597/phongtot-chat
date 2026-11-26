using System.Collections.Concurrent;
using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.Service.Integrations.Realtime;

/// <summary>
/// Online / typing lưu trong bộ nhớ (một máy chủ, không Redis). Mở rộng nhiều máy: thay bằng cài đặt Redis
/// cùng interface <see cref="IPresenceTracker"/>, không đổi nghiệp vụ.
/// </summary>
public sealed class InMemoryPresenceTracker : IPresenceTracker
{
    public static readonly TimeSpan TypingThrottle = TimeSpan.FromSeconds(3);
    private const int TypingPruneThreshold = 10_000;

    private readonly Dictionary<long, HashSet<string>> _connections = [];
    private readonly ConcurrentDictionary<(long ParticipantId, Guid ConversationId), DateTime> _typing = new();
    private readonly object _gate = new();
    private int _connectionCount;

    public int ConnectionCount => Volatile.Read(ref _connectionCount);

    public bool Connected(long participantId, string connectionId)
    {
        lock (_gate)
        {
            if (!_connections.TryGetValue(participantId, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                _connections[participantId] = set;
            }

            if (set.Add(connectionId))
            {
                _connectionCount++;
            }

            return set.Count == 1;
        }
    }

    public bool Disconnected(long participantId, string connectionId)
    {
        lock (_gate)
        {
            if (!_connections.TryGetValue(participantId, out var set) || !set.Remove(connectionId))
            {
                return false;
            }

            _connectionCount--;
            if (set.Count > 0)
            {
                return false;
            }

            _connections.Remove(participantId);
            return true;
        }
    }

    public bool IsOnline(long participantId)
    {
        lock (_gate)
        {
            return _connections.ContainsKey(participantId);
        }
    }

    public bool TryRegisterTyping(long participantId, Guid conversationId, DateTime utcNow)
    {
        if (_typing.Count > TypingPruneThreshold)
        {
            foreach (var entry in _typing.Where(e => utcNow - e.Value > TypingThrottle))
            {
                _typing.TryRemove(entry.Key, out _);
            }
        }

        var key = (participantId, conversationId);
        while (true)
        {
            if (!_typing.TryGetValue(key, out var last))
            {
                if (_typing.TryAdd(key, utcNow))
                {
                    return true;
                }

                continue;
            }

            if (utcNow - last < TypingThrottle)
            {
                return false;
            }

            if (_typing.TryUpdate(key, utcNow, last))
            {
                return true;
            }
        }
    }
}
