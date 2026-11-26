using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.Api.Realtime;

/// <summary>
/// Số đo OpenTelemetry (meter "PhongTot.Chat"), xuất ở /metrics (Prometheus):
/// <c>chat_signalr_connections</c> (gauge), <c>chat_messages_sent_total</c> (counter → rate() = tin/phút).
/// Lỗi 5xx lấy từ instrumentation ASP.NET Core (http.server.request.duration theo status).
/// </summary>
public sealed class ChatMetrics : IDisposable
{
    public const string MeterName = "PhongTot.Chat";

    private readonly Meter _meter;
    private readonly Counter<long> _messages;

    public ChatMetrics(IMeterFactory factory, IPresenceTracker presence)
    {
        _meter = factory.Create(MeterName);
        _meter.CreateObservableGauge("chat.signalr.connections", () => presence.ConnectionCount, description: "Số kết nối SignalR đang mở");
        _messages = _meter.CreateCounter<long>("chat.messages.sent", description: "Số tin nhắn đã gửi");
    }

    public void MessageSent(string channel) => _messages.Add(1, new KeyValuePair<string, object?>("channel", channel));

    public void Dispose() => _meter.Dispose();
}

/// <summary>
/// Rate limit Hub (cửa sổ trượt, trong bộ nhớ): gửi tin 20 / 10 giây / người; các method khác (Typing, MarkRead,
/// JoinConversation…) 60 / 10 giây / người (S-12). REST dùng ASP.NET Core RateLimiter (policy "send").
/// </summary>
public sealed class HubSendRateLimiter(TimeProvider time)
{
    public const int PermitLimit = 20;
    public const int OtherPermitLimit = 60;
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    public enum Bucket
    {
        Send = 0,
        Other = 1,
    }

    private readonly ConcurrentDictionary<(long ParticipantId, Bucket Bucket), Queue<DateTime>> _hits = new();

    public bool TryAcquire(long participantId) => TryAcquire(participantId, Bucket.Send);

    public bool TryAcquire(long participantId, Bucket bucket)
    {
        var limit = bucket == Bucket.Send ? PermitLimit : OtherPermitLimit;
        var now = time.GetUtcNow().UtcDateTime;
        var queue = _hits.GetOrAdd((participantId, bucket), _ => new Queue<DateTime>());
        lock (queue)
        {
            while (queue.Count > 0 && now - queue.Peek() >= Window)
            {
                queue.Dequeue();
            }

            if (queue.Count >= limit)
            {
                return false;
            }

            queue.Enqueue(now);
            return true;
        }
    }
}
