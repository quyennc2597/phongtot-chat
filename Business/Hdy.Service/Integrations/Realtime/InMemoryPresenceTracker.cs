using System.Collections.Concurrent;
using Hdy.Service.Abstractions;

namespace Hdy.Service.Integrations.Realtime;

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

    /// <summary>connectionId → (participant, hội thoại đang xem). Khóa chung <see cref="_gate"/> với <see cref="_connections"/>.</summary>
    private readonly Dictionary<string, (long ParticipantId, Guid ConversationId)> _viewing = new(StringComparer.Ordinal);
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
            _viewing.Remove(connectionId);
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

    public void SetViewing(long participantId, string connectionId, Guid? conversationId)
    {
        lock (_gate)
        {
            // Chỉ nhận cho kết nối còn sống của chính người đó (tránh rò bộ nhớ nếu gọi sau khi ngắt).
            if (conversationId is not { } id || !_connections.TryGetValue(participantId, out var set) || !set.Contains(connectionId))
            {
                _viewing.Remove(connectionId);
                return;
            }

            _viewing[connectionId] = (participantId, id);
        }
    }

    public bool IsViewing(long participantId, Guid conversationId)
    {
        lock (_gate)
        {
            if (!_connections.TryGetValue(participantId, out var set))
            {
                return false;
            }

            foreach (var connectionId in set)
            {
                if (_viewing.TryGetValue(connectionId, out var v) && v.ParticipantId == participantId && v.ConversationId == conversationId)
                {
                    return true;
                }
            }

            return false;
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
