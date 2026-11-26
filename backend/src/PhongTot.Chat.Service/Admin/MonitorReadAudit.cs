using System.Collections.Concurrent;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin;

/// <summary>
/// Quyết định #30: admin (không phải thành viên) đọc tin / chi tiết / tệp của hội thoại → ghi AdminAuditLogs <c>monitor_read</c>,
/// tối đa 1 bản ghi / admin / hội thoại / giờ (bộ nhớ trong tiến trình).
/// </summary>
public sealed class MonitorReadThrottle
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(1);
    private const int PruneThreshold = 10_000;

    private readonly ConcurrentDictionary<(long AdminId, Guid ConversationId), DateTime> _last = new();

    public bool ShouldRecord(long adminId, Guid conversationId, DateTime utcNow)
    {
        if (_last.Count > PruneThreshold)
        {
            foreach (var entry in _last.Where(e => utcNow - e.Value >= Window))
            {
                _last.TryRemove(entry.Key, out _);
            }
        }

        var key = (adminId, conversationId);
        while (true)
        {
            if (!_last.TryGetValue(key, out var last))
            {
                if (_last.TryAdd(key, utcNow))
                {
                    return true;
                }

                continue;
            }

            if (utcNow - last < Window)
            {
                return false;
            }

            if (_last.TryUpdate(key, utcNow, last))
            {
                return true;
            }
        }
    }
}

/// <summary>Ghi audit <c>monitor_read</c> khi admin đọc hội thoại mà mình không phải thành viên.</summary>
public sealed class MonitorReadAuditor(IUnitOfWork unitOfWork, AdminAuditWriter audit, MonitorReadThrottle throttle, IClock clock)
{
    public async Task RecordIfMonitoringAsync(Actor actor, Conversation conversation, string what, CancellationToken ct)
    {
        if (!actor.IsAdmin || conversation.IsMember(actor.ParticipantId) || !throttle.ShouldRecord(actor.ParticipantId, conversation.Id, clock.UtcNow))
        {
            return;
        }

        audit.Record(actor, AdminActions.MonitorRead, AuditTargets.Conversation, conversation.Id.ToString("D"), new { what });
        await unitOfWork.SaveChangesAsync(ct);
    }
}
