using Hdy.Common.Enums;

namespace Hdy.Dto.Models;

/// <summary>Một dòng trong danh sách hội thoại (đọc bằng Dapper).</summary>
public sealed record ConversationListItemDto
{
    public Guid Id { get; init; }

    public ConversationType TypeId { get; init; }

    public ConversationStatus StatusId { get; init; }

    public ContextType ContextTypeId { get; init; }

    public string? ContextId { get; init; }

    public string? ContextTitle { get; init; }

    public long? LastMessageId { get; init; }

    public DateTime? LastMessageAt { get; init; }

    public string? LastMessagePreview { get; init; }

    /// <summary>True nếu tin cuối do chính người xem gửi (hiển thị "Bạn: ...").</summary>
    public bool LastMessageIsMine { get; init; }

    public int UnreadCount { get; init; }

    public bool IsFlagged { get; init; }

    public long? AssignedAdminParticipantId { get; init; }

    /// <summary>
    /// (Chỉ admin) Ai đang xử lý theo góc nhìn người xem: <c>unassigned</c> (hỗ trợ chưa ai nhận), <c>mine</c>, <c>others</c>; null = không áp dụng.
    /// </summary>
    public string? Assignment { get; init; }

    /// <summary>(Chỉ admin) Tên nhân viên đang xử lý — không bao giờ trả cho người dùng.</summary>
    public string? AssignedAdminName { get; init; }

    public CounterpartDto Counterpart { get; init; } = CounterpartDto.Support;

    /// <summary>Cặp vai trò, dùng cho admin giám sát (vd. Customer↔Broker).</summary>
    public CounterpartDto? SecondParty { get; init; }
}

/// <summary>Người ở phía bên kia của hội thoại (theo góc nhìn người xem).</summary>
public sealed record CounterpartDto(long ParticipantId, string DisplayName, string? AvatarUrl, AppType AppTypeId, string? PhoneMasked)
{
    /// <summary>Đội hỗ trợ (participantId 0) — số điện thoại là hotline cố định <see cref="SupportIdentity.Phone"/>.</summary>
    public static CounterpartDto Support => new(0, SupportIdentity.DisplayName, null, AppType.Admin, SupportIdentity.Phone) { Phone = SupportIdentity.Phone };

    public bool IsOnline { get; init; }

    public string? UserId { get; init; }

    /// <summary>Số điện thoại đầy đủ (chỉ chữ số) — chỉ trả cho admin (D-052; người dùng: cả Phone lẫn PhoneMasked đều null).</summary>
    public string? Phone { get; init; }
}

public sealed record MemberReadStateDto(long ParticipantId, long LastReadMessageId);

public enum ConversationFilter
{
    All = 0,
    Unread = 1,
    Support = 2,
}

/// <summary>Hộp thư admin: lọc theo người đang xử lý (D-046).</summary>
public enum AdminAssignment
{
    All = 0,

    /// <summary>Hỗ trợ chưa admin nào nhận.</summary>
    Unassigned = 1,

    /// <summary>Đang giao cho tôi.</summary>
    Mine = 2,

    /// <summary>Đang giao cho admin khác.</summary>
    Others = 3,
}

/// <summary>Truy vấn danh sách — keyset theo (LastMessageAt, Id).</summary>
public sealed record ConversationListQuery(
    long ParticipantId,
    bool IsAdminInbox,
    ConversationFilter Filter,
    AppType? Role,
    string? Keyword,
    DateTime? CursorLastMessageAt,
    Guid? CursorId,
    int Limit,
    AdminAssignment Assignment = AdminAssignment.All,
    bool FullPhone = false);

public sealed record ConversationPage(IReadOnlyList<ConversationListItemDto> Items, string? NextCursor);
