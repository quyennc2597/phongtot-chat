using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Repository.Models;

/// <summary>Tin nhắn trả về client. Tin bị ẩn không có Content/Payload.</summary>
public sealed record MessageDto
{
    public long Id { get; init; }

    public Guid ConversationId { get; init; }

    public Guid ClientMsgId { get; init; }

    public long? SenderParticipantId { get; init; }

    /// <summary>Admin gửi hiển thị "Phòng Tốt Hỗ trợ"; tên nhân viên nằm ở <see cref="SenderStaffName"/>.</summary>
    public string? SenderDisplayName { get; init; }

    public string? SenderStaffName { get; init; }

    public AppType? SenderAppTypeId { get; init; }

    public MessageType TypeId { get; init; }

    public string? Content { get; init; }

    public string? Payload { get; init; }

    public MessageStatus StatusId { get; init; }

    /// <summary>Chỉ trả cho admin.</summary>
    public string? FlagReason { get; init; }

    public DateTime CreatedAt { get; init; }

    /// <summary>Tin được trả lời (trích dẫn ngắn). null nếu tin này không trả lời tin nào.</summary>
    public MessageReplyDto? ReplyTo { get; init; }

    /// <summary>Che nội dung tin bị ẩn/xoá đối với người dùng thường.</summary>
    public MessageDto Redact(bool includeModeration)
    {
        var hidden = StatusId != MessageStatus.Sent;
        return this with
        {
            Content = hidden && !includeModeration ? null : Content,
            Payload = hidden && !includeModeration ? null : Payload,
            FlagReason = includeModeration ? FlagReason : null,
            ReplyTo = hidden && !includeModeration ? null : ReplyTo,
        };
    }
}

/// <summary>
/// Trích dẫn tin được trả lời: chỉ người gửi + chuỗi xem trước (≤ 200 ký tự, "[Ảnh]"… với tin không phải chữ).
/// Tin gốc đã bị ẩn/xoá → <see cref="Unavailable"/> = true và không có Preview.
/// </summary>
public sealed record MessageReplyDto(long Id, string? SenderDisplayName, MessageType TypeId, string? Preview, bool Unavailable);

/// <summary>Kết quả gửi tin trả cho client (ghép với optimistic UI theo ClientMsgId).</summary>
public sealed record SendMessageResult(long MessageId, Guid ClientMsgId, DateTime CreatedAt, bool Duplicate);
