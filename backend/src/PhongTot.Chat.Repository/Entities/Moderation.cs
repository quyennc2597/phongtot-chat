using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Exceptions;

namespace PhongTot.Chat.Repository.Entities;

/// <summary>Người dùng chặn người khác. Người bị chặn không gửi được tin cho người chặn.</summary>
public sealed class UserBlock
{
    private UserBlock()
    {
    }

    public long BlockerParticipantId { get; private set; }

    public long BlockedParticipantId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static UserBlock Create(long blocker, long blocked, DateTime utcNow)
    {
        if (blocker == blocked)
        {
            throw new DomainException(DomainErrors.NotAllowed, "Không thể tự chặn chính mình.");
        }

        return new UserBlock { BlockerParticipantId = blocker, BlockedParticipantId = blocked, CreatedAt = utcNow };
    }
}

/// <summary>Báo cáo tin nhắn (App Store Guideline 1.2).</summary>
public sealed class MessageReport
{
    private MessageReport()
    {
    }

    public long Id { get; private set; }

    public long MessageId { get; private set; }

    public long ReporterParticipantId { get; private set; }

    public ReportReason Reason { get; private set; }

    public string? Note { get; private set; }

    public ReportStatus Status { get; private set; } = ReportStatus.Open;

    public long? HandledByParticipantId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? HandledAt { get; private set; }

    public static MessageReport Create(long messageId, long reporterId, ReportReason reason, string? note, DateTime utcNow) => new()
    {
        MessageId = messageId,
        ReporterParticipantId = reporterId,
        Reason = reason,
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 500)],
        CreatedAt = utcNow,
    };

    public void Resolve(ChatParticipant admin, bool accepted, DateTime utcNow)
    {
        if (!admin.IsAdmin)
        {
            throw new DomainException(DomainErrors.NotAllowed, "Chỉ admin xử lý báo cáo.");
        }

        if (Status != ReportStatus.Open)
        {
            throw new DomainException(DomainErrors.AlreadyHandled, "Báo cáo đã được xử lý.");
        }

        Status = accepted ? ReportStatus.Resolved : ReportStatus.Rejected;
        HandledByParticipantId = admin.Id;
        HandledAt = utcNow;
    }
}

/// <summary>Token FCM của thiết bị.</summary>
public sealed class DeviceToken
{
    private DeviceToken()
    {
    }

    public long Id { get; private set; }

    public long ParticipantId { get; private set; }

    public DevicePlatform Platform { get; private set; }

    public string Token { get; private set; } = string.Empty;

    public string? AppVersion { get; private set; }

    public DateTime LastSeenAt { get; private set; }

    public static DeviceToken Create(long participantId, DevicePlatform platform, string token, string? appVersion, DateTime utcNow) => new()
    {
        ParticipantId = participantId,
        Platform = platform,
        Token = token,
        AppVersion = appVersion,
        LastSeenAt = utcNow,
    };

    /// <summary>Token có thể chuyển chủ khi người khác đăng nhập trên cùng thiết bị.</summary>
    public void Refresh(long participantId, DevicePlatform platform, string? appVersion, DateTime utcNow)
    {
        ParticipantId = participantId;
        Platform = platform;
        AppVersion = appVersion;
        LastSeenAt = utcNow;
    }
}
