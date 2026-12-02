using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Repository.Models;

/// <summary>Truy vấn giám sát (chỉ đọc) — keyset theo (LastMessageAt, Id).</summary>
/// <param name="Pair">Lọc cặp vai trò, vd. "1-2" (Customer↔Broker), "2-3" (Broker↔Host).</param>
public sealed record MonitorQuery(bool? Flagged, string? Pair, string? Keyword, DateTime? CursorLastMessageAt, Guid? CursorId, int Limit);

/// <summary>Số đếm cho thanh trên / sidebar admin.</summary>
public sealed record MonitorCountsDto(int MyInbox, int MyInboxUnread, int Monitored, int Flagged, int OpenReports);

public sealed record MessageTemplateDto(int Id, string Title, string Body, AppType? TargetAppTypeId, bool IsActive, int SortOrder, TemplateKind TypeId = TemplateKind.AdminReply);
