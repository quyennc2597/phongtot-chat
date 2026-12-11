using Hdy.Common.Enums;

namespace Hdy.Repository.Repositories;

// Các lớp "row" phẳng để Dapper đổ dữ liệu (khớp tên cột trong SQL), sau đó *RepositoryImpl
// chuyển sang DTO trong Models (gắn DateTimeKind.Utc, áp góc nhìn người xem).

internal sealed class MessageRow
{
    public long Id { get; set; }

    public Guid ConversationId { get; set; }

    public Guid ClientMsgId { get; set; }

    public long? SenderParticipantId { get; set; }

    public string? SenderName { get; set; }

    public AppType? SenderAppTypeId { get; set; }

    public MessageType TypeId { get; set; }

    public string? Content { get; set; }

    public string? Payload { get; set; }

    public MessageStatus StatusId { get; set; }

    public string? FlagReason { get; set; }

    public DateTime CreatedAt { get; set; }

    // --- Tin được trả lời (LEFT JOIN, null nếu không trả lời) ---
    public long? ReplyId { get; set; }

    public string? ReplySenderName { get; set; }

    public AppType? ReplySenderAppTypeId { get; set; }

    public MessageType? ReplyTypeId { get; set; }

    public string? ReplyContent { get; set; }

    public MessageStatus? ReplyStatusId { get; set; }
}

internal sealed class ConversationRow
{
    public Guid Id { get; set; }

    public ConversationType TypeId { get; set; }

    public ConversationStatus StatusId { get; set; }

    public ContextType ContextTypeId { get; set; }

    public string? ContextId { get; set; }

    public string? ContextTitle { get; set; }

    public long? LastMessageId { get; set; }

    public DateTime? LastMessageAt { get; set; }

    public string? LastMessagePreview { get; set; }

    public long? LastSenderId { get; set; }

    public MessageStatus? LastMessageStatusId { get; set; }

    public int UnreadCount { get; set; }

    public bool IsFlagged { get; set; }

    public bool IsMember { get; set; }

    public long? AssignedAdminParticipantId { get; set; }

    public string? AssignedAdminName { get; set; }

    public long? Cp1Id { get; set; }

    public string? Cp1UserId { get; set; }

    public string? Cp1Name { get; set; }

    public string? Cp1Avatar { get; set; }

    public AppType? Cp1AppType { get; set; }

    public string? Cp1Phone { get; set; }

    public string? Cp1PhoneFull { get; set; }

    public long? Cp2Id { get; set; }

    public string? Cp2UserId { get; set; }

    public string? Cp2Name { get; set; }

    public string? Cp2Avatar { get; set; }

    public AppType? Cp2AppType { get; set; }

    public string? Cp2Phone { get; set; }

    public string? Cp2PhoneFull { get; set; }
}

internal sealed class SupportStaffRow
{
    public long Id { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string? AvatarUrl { get; set; }

    public int OpenAssigned { get; set; }
}

internal sealed class ParticipantRow
{
    public long Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string? UserName { get; set; }

    public AppType AppTypeId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string? AvatarUrl { get; set; }

    public string? PhoneMasked { get; set; }

    public string? Phone { get; set; }

    public ParticipantStatus StatusId { get; set; }
}

internal sealed class TemplateRow
{
    public int Id { get; set; }

    public TemplateKind TypeId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public AppType? TargetAppTypeId { get; set; }

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }
}

internal sealed class CountsRow
{
    public int MyInbox { get; set; }

    public int MyInboxUnread { get; set; }

    public int Monitored { get; set; }

    public int Flagged { get; set; }

    public int OpenReports { get; set; }
}
