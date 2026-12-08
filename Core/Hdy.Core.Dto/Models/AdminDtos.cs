using Hdy.Common.Enums;

namespace Hdy.Dto.Models;

/// <summary>Truy vấn giám sát (chỉ đọc) — keyset theo (LastMessageAt, Id).</summary>
/// <param name="Pair">Lọc cặp vai trò, vd. "1-2" (Customer↔Broker), "2-3" (Broker↔Host).</param>
public sealed record MonitorQuery(bool? Flagged, string? Pair, string? Keyword, DateTime? CursorLastMessageAt, Guid? CursorId, int Limit);

/// <summary>
/// Nhân viên hỗ trợ (admin đã từng vào chat) để "Chuyển cho nhân viên khác" (D-047).
/// <paramref name="OpenAssigned"/> = số hội thoại Hỗ trợ đang mở giao cho người này.
/// </summary>
public sealed record SupportStaffDto(long ParticipantId, string DisplayName, string? AvatarUrl, int OpenAssigned)
{
    public bool IsOnline { get; init; }

    public bool IsMe { get; init; }
}

/// <summary>Số đếm cho thanh trên / sidebar admin.</summary>
public sealed record MonitorCountsDto(int MyInbox, int MyInboxUnread, int Monitored, int Flagged, int OpenReports);

public sealed record MessageTemplateDto(int Id, string Title, string Body, AppType? TargetAppTypeId, bool IsActive, int SortOrder, TemplateKind TypeId = TemplateKind.AdminReply);
