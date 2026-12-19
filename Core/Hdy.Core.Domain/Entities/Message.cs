using System.Globalization;
using Hdy.Common.Enums;
using Hdy.Domain.Exceptions;

namespace Hdy.Domain.Entities;

/// <summary>Tin nhắn. Bảng lớn nhất; clustered theo (ConversationId, Id).</summary>
public sealed class Message : AuditableEntity
{
    public const int MaxContentLength = 4000;

    private Message()
    {
    }

    public long Id { get; private set; }

    public Guid ConversationId { get; private set; }

    /// <summary>NULL = tin hệ thống.</summary>
    public long? SenderParticipantId { get; private set; }

    /// <summary>GUID do client sinh, chống trùng khi gửi lại.</summary>
    public Guid ClientMsgId { get; private set; }

    public MessageType TypeId { get; private set; }

    public string? Content { get; private set; }

    /// <summary>JSON theo loại tin (xem PROMPT mục 6.2).</summary>
    public string? Payload { get; private set; }

    public MessageStatus StatusId { get; private set; } = MessageStatus.Sent;

    public string? FlagReason { get; private set; }

    /// <summary>Tin được trả lời (trích dẫn). Luôn cùng hội thoại — Service kiểm tra trước khi tạo.</summary>
    public long? ReplyToMessageId { get; private set; }

    public bool IsVisible => StatusId == MessageStatus.Sent;

    public static Message Create(Guid conversationId, long senderParticipantId, Guid clientMsgId, MessageType type, string? content, string? payload, DateTime utcNow, long? replyToMessageId = null)
    {
        if (replyToMessageId is <= 0)
        {
            throw new DomainException(DomainErrors.InvalidContent, "Tin trả lời không hợp lệ.");
        }

        if (type == MessageType.System)
        {
            throw new DomainException(DomainErrors.InvalidContent, "Người dùng không gửi được tin hệ thống.");
        }

        if (clientMsgId == Guid.Empty)
        {
            throw new DomainException(DomainErrors.InvalidContent, "ClientMsgId bắt buộc.");
        }

        var trimmed = content?.Trim();
        if (type == MessageType.Text && string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException(DomainErrors.InvalidContent, "Nội dung tin trống.");
        }

        if (trimmed is { Length: > MaxContentLength })
        {
            throw new DomainException(DomainErrors.InvalidContent, "Tin nhắn quá dài.");
        }

        if (type != MessageType.Text && string.IsNullOrWhiteSpace(payload))
        {
            throw new DomainException(DomainErrors.InvalidContent, "Tin dạng thẻ/tệp cần Payload.");
        }

        return new Message
        {
            ConversationId = conversationId,
            SenderParticipantId = senderParticipantId,
            ClientMsgId = clientMsgId,
            TypeId = type,
            Content = string.IsNullOrEmpty(trimmed) ? null : trimmed,
            Payload = payload,
            CreatedDate = utcNow,
            ReplyToMessageId = replyToMessageId,
        };
    }

    /// <summary>Nội dung tin cuộc gọi (D-052): "Cuộc gọi nhỡ từ &lt;tên người bấm gọi&gt;".</summary>
    public static string MissedCallText(string? callerName)
    {
        var name = callerName?.Trim();
        var text = string.IsNullOrEmpty(name) ? "Cuộc gọi nhỡ" : $"Cuộc gọi nhỡ từ {name}";
        return text.Length <= MaxContentLength ? text : text[..MaxContentLength];
    }

    /// <summary>Chuỗi xem trước theo loại tin (dùng cho danh sách hội thoại và trích dẫn khi trả lời).</summary>
    public static string PreviewOf(MessageType type, string? content)
    {
        var preview = type switch
        {
            MessageType.Text or MessageType.System => content ?? string.Empty,
            MessageType.Image => "[Ảnh]",
            MessageType.Video => "[Video]",
            MessageType.File => "[Tệp]",
            MessageType.Location => "[Vị trí]",
            MessageType.RoomCard => "[Thẻ phòng]",
            MessageType.Appointment => "[Lịch hẹn]",
            MessageType.Deposit => "[Phiếu đặt cọc]",
            MessageType.Call => string.IsNullOrEmpty(content) ? "[Cuộc gọi nhỡ]" : $"[{content}]",
            _ => string.Empty,
        };
        return preview.Length <= 200 ? preview : preview[..200];
    }

    /// <summary>Độ dài tối đa của nội dung push (gồm cả dấu "…").</summary>
    public const int MaxPushLength = 200;

    /// <summary>
    /// Nội dung push. Khác <see cref="BuildPreview"/>: viết thành câu, và không nhắc tên người gửi vì tên đã ở tiêu đề.
    /// </summary>
    public string BuildPushBody() => TypeId switch
    {
        MessageType.Image => "Đã gửi một ảnh",
        MessageType.Video => "Đã gửi một video",
        MessageType.File => "Đã gửi một tệp",
        MessageType.Location => "Đã chia sẻ vị trí",
        MessageType.RoomCard => "Đã gửi thông tin phòng",
        MessageType.Appointment => "Đã gửi lịch hẹn xem phòng",
        MessageType.Deposit => "Đã gửi phiếu đặt cọc",
        MessageType.Call => "Cuộc gọi nhỡ",
        _ => Shorten(Content ?? string.Empty, MaxPushLength),
    };

    /// <summary>Cắt kèm "…", không cắt giữa một ký tự hiển thị (emoji, chữ có dấu tổ hợp).</summary>
    private static string Shorten(string text, int max)
    {
        if (text.Length <= max)
        {
            return text;
        }

        var end = 0;
        while (true)
        {
            var next = end + StringInfo.GetNextTextElementLength(text, end);
            if (next > max - 1)
            {
                break;
            }

            end = next;
        }

        return text[..end].TrimEnd() + "…";
    }

    /// <summary>Tin hệ thống (không có người gửi). <paramref name="payload"/>: JSON kèm theo, vd. <c>{"pageUrl":"..."}</c> của tin "Khách đang xem".</summary>
    public static Message CreateSystem(Guid conversationId, string content, DateTime utcNow, string? payload = null) => new()
    {
        ConversationId = conversationId,
        SenderParticipantId = null,
        ClientMsgId = Guid.NewGuid(),
        TypeId = MessageType.System,
        Payload = payload,
        Content = content.Length <= MaxContentLength ? content : content[..MaxContentLength],
        CreatedDate = utcNow,
    };

    /// <summary>Đánh dấu tin bị bộ lọc tự động gắn cờ (vd. off_platform_payment).</summary>
    public void Flag(string reason) => FlagReason = reason.Length <= 100 ? reason : reason[..100];

    public void ClearFlag() => FlagReason = null;

    /// <summary>Admin ẩn tin. Lý do ghi vào AdminAuditLogs ở tầng Service.</summary>
    public void Hide(ChatParticipant by, DateTime utcNow)
    {
        if (!by.IsAdmin)
        {
            throw new DomainException(DomainErrors.NotAllowed, "Chỉ admin được ẩn tin.");
        }

        if (StatusId == MessageStatus.HiddenByAdmin)
        {
            throw new DomainException(DomainErrors.AlreadyHandled, "Tin đã bị ẩn.");
        }

        StatusId = MessageStatus.HiddenByAdmin;
    }

    public void DeleteBySender(long participantId, DateTime utcNow)
    {
        if (SenderParticipantId != participantId)
        {
            throw new DomainException(DomainErrors.NotAllowed, "Chỉ người gửi được xoá tin.");
        }

        StatusId = MessageStatus.DeletedBySender;
        SoftDelete();
    }

    /// <summary>Chuỗi xem trước cho danh sách hội thoại (tối đa 200 ký tự).</summary>
    public string BuildPreview() => PreviewOf(TypeId, Content);
}
