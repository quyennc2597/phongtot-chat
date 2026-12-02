using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Repository.Models;

// =====================================================================================================================
// Báo cáo quản lý tin nhắn cho admin (D-038). Ngày = ngày theo giờ máy chủ (cùng chuẩn cột CreatedDate), dạng "yyyy-MM-dd".
// Khoảng thời gian: [From, To) — To là đầu ngày SAU ngày cuối cùng.
// =====================================================================================================================

/// <summary>Số đếm theo một mã (TypeId, Reason…).</summary>
public sealed record CountByKey
{
    public int Key { get; init; }

    public int Count { get; init; }
}

/// <summary>Số đếm theo một chuỗi (lý do gắn cờ…).</summary>
public sealed record CountByText
{
    public string Key { get; init; } = string.Empty;

    public int Count { get; init; }
}

// ---------------------------------------------------------------- 1. Lưu lượng tin nhắn

/// <summary>Một ngày: số tin theo vai trò người gửi, người gửi hoạt động, hội thoại mới.</summary>
public sealed record MessageVolumeDay
{
    public string Day { get; init; } = string.Empty;

    public int Total { get; init; }

    public int Customer { get; init; }

    public int Broker { get; init; }

    public int Host { get; init; }

    public int Admin { get; init; }

    /// <summary>Tin hệ thống (không có người gửi).</summary>
    public int System { get; init; }

    public int ActiveSenders { get; init; }

    public int NewConversations { get; init; }
}

public sealed record MessageVolumeTotals
{
    public int Messages { get; init; }

    public int NewConversations { get; init; }

    /// <summary>Số người (participant) có gửi ít nhất 1 tin trong kỳ.</summary>
    public int ActiveSenders { get; init; }

    /// <summary>Số hội thoại có ít nhất 1 tin trong kỳ.</summary>
    public int ActiveConversations { get; init; }

    /// <summary>Tin bị thu hồi (IsDeleted = 1) trong số tin của kỳ.</summary>
    public int Recalled { get; init; }
}

public sealed record MessageVolumeReport(MessageVolumeTotals Totals, IReadOnlyList<MessageVolumeDay> Days, IReadOnlyList<CountByKey> ByTypeId);

// ---------------------------------------------------------------- 2. Chất lượng hỗ trợ

/// <summary>Một hội thoại hỗ trợ: lúc người dùng hỏi lần đầu và lúc Phòng Tốt Hỗ trợ trả lời lần đầu (null = chưa trả lời).</summary>
public sealed record SupportFirstReplyRow
{
    public Guid ConversationId { get; init; }

    public ConversationStatus StatusId { get; init; }

    public long? AgentParticipantId { get; init; }

    /// <summary>Phút từ tin đầu của người dùng tới phản hồi đầu của admin; null = chưa phản hồi.</summary>
    public double? FirstReplyMinutes { get; init; }
}

/// <summary>Hoạt động của một admin trong kỳ.</summary>
public sealed record SupportAgentActivityRow
{
    public long ParticipantId { get; init; }

    public string DisplayName { get; init; } = string.Empty;

    public int MessagesSent { get; init; }

    public int Resolved { get; init; }
}

public sealed record SupportAgentRow(
    long ParticipantId,
    string DisplayName,
    int FirstReplies,
    double? AvgFirstReplyMinutes,
    int MessagesSent,
    int Resolved);

public sealed record SupportReport(
    int Conversations,
    int Replied,
    int Unreplied,
    double? AvgFirstReplyMinutes,
    double? MedianFirstReplyMinutes,
    double? RepliedWithin5MinutesPercent,
    double? RepliedWithin1HourPercent,
    int Resolved,
    IReadOnlyList<SupportAgentRow> Agents);

// ---------------------------------------------------------------- 3. Môi giới / chủ nhà trả lời khách

public sealed record ResponderRow
{
    public long ParticipantId { get; init; }

    public string DisplayName { get; init; } = string.Empty;

    public AppType AppTypeId { get; init; }

    /// <summary>Số hội thoại khách mở (khách nhắn trước) trong kỳ.</summary>
    public int Received { get; init; }

    public int Replied { get; init; }

    public double? AvgFirstReplyMinutes { get; init; }

    public int Unreplied => Received - Replied;

    public double ReplyRatePercent => Received == 0 ? 0 : Math.Round(Replied * 100.0 / Received, 1);
}

public sealed record ResponderReport(int Received, int Replied, double? ReplyRatePercent, double? AvgFirstReplyMinutes, IReadOnlyList<ResponderRow> Rows);

// ---------------------------------------------------------------- 4. Hội thoại tồn đọng

/// <summary>Hội thoại mà tin cuối là của khách (hoặc của người dùng trong hội thoại hỗ trợ) và chưa ai trả lời.</summary>
public sealed record BacklogRow
{
    public Guid ConversationId { get; init; }

    public ConversationType TypeId { get; init; }

    public string? ContextTitle { get; init; }

    public string? LastMessagePreview { get; init; }

    /// <summary>UTC.</summary>
    public DateTime LastMessageAt { get; init; }

    public int WaitingMinutes { get; init; }

    public long SenderParticipantId { get; init; }

    public string SenderName { get; init; } = string.Empty;

    public AppType SenderAppTypeId { get; init; }

    /// <summary>Người cần trả lời; null với hội thoại hỗ trợ (= Phòng Tốt Hỗ trợ).</summary>
    public long? WaitingForParticipantId { get; init; }

    public string? WaitingForName { get; init; }

    public AppType? WaitingForAppTypeId { get; init; }
}

public sealed record BacklogSummary
{
    public int Total { get; init; }

    public int Under1Hour { get; init; }

    public int From1To4Hours { get; init; }

    public int From4To24Hours { get; init; }

    public int Over24Hours { get; init; }

    public int Support { get; init; }

    public int Direct { get; init; }
}

public sealed record BacklogReport(BacklogSummary Summary, IReadOnlyList<BacklogRow> Rows);

// ---------------------------------------------------------------- 5. Kiểm duyệt & vi phạm

public sealed record ModerationDay
{
    public string Day { get; init; } = string.Empty;

    public int Flagged { get; init; }

    public int Hidden { get; init; }

    public int Recalled { get; init; }

    public int Reports { get; init; }
}

public sealed record ModerationTotals
{
    public int Flagged { get; init; }

    public int Hidden { get; init; }

    public int Recalled { get; init; }

    public int Reports { get; init; }

    public int ReportsOpen { get; init; }

    /// <summary>Số lần admin đổi trạng thái tài khoản (hạn chế / khoá / mở lại).</summary>
    public int Restrictions { get; init; }
}

public sealed record ReportedParticipantRow
{
    public long ParticipantId { get; init; }

    public string DisplayName { get; init; } = string.Empty;

    public AppType AppTypeId { get; init; }

    public ParticipantStatus StatusId { get; init; }

    public int Reports { get; init; }

    public int HiddenMessages { get; init; }
}

public sealed record ModerationReport(
    ModerationTotals Totals,
    IReadOnlyList<ModerationDay> Days,
    IReadOnlyList<CountByText> FlagReasons,
    IReadOnlyList<CountByKey> ReportReasons,
    IReadOnlyList<ReportedParticipantRow> TopReported);
