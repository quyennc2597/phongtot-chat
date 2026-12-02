using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Repository.Models;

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

    public CounterpartDto Counterpart { get; init; } = CounterpartDto.Support;

    /// <summary>Cặp vai trò, dùng cho admin giám sát (vd. Customer↔Broker).</summary>
    public CounterpartDto? SecondParty { get; init; }
}

/// <summary>Người ở phía bên kia của hội thoại (theo góc nhìn người xem).</summary>
public sealed record CounterpartDto(long ParticipantId, string DisplayName, string? AvatarUrl, AppType AppTypeId, string? PhoneMasked)
{
    public static readonly CounterpartDto Support = new(0, SupportIdentity.DisplayName, null, AppType.Admin, null);

    public bool IsOnline { get; init; }

    public string? UserId { get; init; }
}

public sealed record MemberReadStateDto(long ParticipantId, long LastReadMessageId);

public enum ConversationFilter
{
    All = 0,
    Unread = 1,
    Support = 2,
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
    int Limit);

public sealed record ConversationPage(IReadOnlyList<ConversationListItemDto> Items, string? NextCursor);
