using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.Service.Integrations.Time;

/// <summary>Đồng hồ thật (UTC), làm tròn tới mili-giây để khớp DATETIME2(3).</summary>
public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    public DateTime UtcNow
    {
        get
        {
            var now = timeProvider.GetUtcNow().UtcDateTime;
            return new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        }
    }
}
