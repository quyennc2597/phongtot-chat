using Hdy.Common.Enums;
using Hdy.Domain.Exceptions;
using Hdy.Domain.ValueObjects;

namespace Hdy.Domain.Entities;

/// <summary>Hội thoại 1-1 (Direct) hoặc hội thoại hỗ trợ (Support). Không có chat nhóm.</summary>
public sealed class Conversation : AuditableEntity
{
    private readonly List<ConversationMember> _members = [];

    private Conversation()
    {
    }

    public Guid Id { get; private set; }

    public ConversationType TypeId { get; private set; }

    public string? PairKey { get; private set; }

    public ContextType ContextTypeId { get; private set; }

    public string? ContextId { get; private set; }

    public string? ContextTitle { get; private set; }

    public long CreatedByParticipantId { get; private set; }

    public long? AssignedAdminParticipantId { get; private set; }

    public ConversationStatus StatusId { get; private set; } = ConversationStatus.Open;

    public long? LastMessageId { get; private set; }

    public DateTime? LastMessageAt { get; private set; }

    public string? LastMessagePreview { get; private set; }

    public bool IsFlagged { get; private set; }

    public IReadOnlyCollection<ConversationMember> Members => _members;

    /// <summary>Mở hội thoại 1-1. Quyền (ai được nhắn ai) do ChatPolicy kiểm tra trước khi gọi.</summary>
    public static Conversation StartDirect(ChatParticipant creator, ChatParticipant target, ConversationContext context, DateTime utcNow)
    {
        if (target.IsAdmin)
        {
            throw new DomainException(DomainErrors.NotAllowed, "Người nhận hội thoại 1-1 không thể là admin.");
        }

        var pairKey = creator.IsAdmin
            ? ValueObjects.PairKey.CreateForSupportTeam(target.Id, context)
            : ValueObjects.PairKey.CreateForPair(creator.Id, target.Id);
        var conversation = new Conversation
        {
            Id = SequentialGuid.Create(utcNow),
            TypeId = ConversationType.Direct,
            PairKey = pairKey.Value,
            CreatedByParticipantId = creator.Id,
            AssignedAdminParticipantId = creator.IsAdmin ? creator.Id : null,
            CreatedDate = utcNow,
        };
        conversation.ApplyContext(context);
        conversation._members.Add(ConversationMember.Create(creator.Id, utcNow));
        conversation._members.Add(ConversationMember.Create(target.Id, utcNow));
        return conversation;
    }

    /// <summary>Hội thoại hỗ trợ: người dùng nhắn tới hộp thư chung "Phòng Tốt Hỗ trợ".</summary>
    public static Conversation StartSupport(ChatParticipant requester, ConversationContext context, DateTime utcNow)
    {
        if (requester.IsAdmin)
        {
            throw new DomainException(DomainErrors.NotAllowed, "Admin không tự mở hội thoại hỗ trợ.");
        }

        var conversation = new Conversation
        {
            Id = SequentialGuid.Create(utcNow),
            TypeId = ConversationType.Support,
            PairKey = null,
            CreatedByParticipantId = requester.Id,
            CreatedDate = utcNow,
        };
        conversation.ApplyContext(context);
        conversation._members.Add(ConversationMember.Create(requester.Id, utcNow));
        return conversation;
    }

    /// <summary>
    /// Hội thoại 1-1 do admin mở là của chung đội admin: admin khác được gửi vào (đứng tên "Phòng Tốt Hỗ trợ")
    /// nhưng KHÔNG được thêm làm thành viên (Direct luôn đúng 2 thành viên).
    /// </summary>
    public bool IsAdminShared => TypeId == ConversationType.Direct && AssignedAdminParticipantId is not null;

    public bool IsMember(long participantId) => _members.Exists(m => m.ParticipantId == participantId);

    public ConversationMember? FindMember(long participantId) => _members.Find(m => m.ParticipantId == participantId);

    /// <summary>Admin trả lời hội thoại hỗ trợ sẽ được thêm làm thành viên (để nhận realtime và đếm chưa đọc).</summary>
    public ConversationMember EnsureMember(long participantId, DateTime utcNow)
    {
        var member = FindMember(participantId);
        if (member is not null)
        {
            return member;
        }

        if (TypeId == ConversationType.Direct)
        {
            throw new DomainException(DomainErrors.NotMember, "Hội thoại 1-1 không thể thêm thành viên.");
        }

        member = ConversationMember.Create(participantId, utcNow);
        _members.Add(member);
        return member;
    }

    /// <summary>
    /// Ghi nhận tin mới: kiểm tra trạng thái, cập nhật tin cuối, tăng chưa đọc cho người khác.
    /// <see cref="OnMessagePersisted"/> phải được gọi sau khi tin có Id.
    /// </summary>
    public void AddMessage(Message message, ChatParticipant? sender)
    {
        if (StatusId == ConversationStatus.Locked && message.TypeId != MessageType.System)
        {
            throw new DomainException(DomainErrors.ConversationLocked, "Cuộc trò chuyện đã bị khóa.");
        }

        if (sender is not null)
        {
            sender.EnsureCanSend();
            if (!IsMember(sender.Id) && !(sender.IsAdmin && IsAdminShared))
            {
                throw new DomainException(DomainErrors.NotMember, "Bạn không phải thành viên cuộc trò chuyện.");
            }
        }

        if (StatusId == ConversationStatus.Resolved && sender is { IsAdmin: false })
        {
            StatusId = ConversationStatus.Open;
        }

        LastMessageAt = message.CreatedDate;
        LastMessagePreview = message.BuildPreview();
        foreach (var member in _members.Where(m => m.ParticipantId != message.SenderParticipantId))
        {
            member.IncrementUnread();
        }

        if (message.FlagReason is not null)
        {
            IsFlagged = true;
        }
    }

    /// <summary>Gọi sau khi INSERT tin (đã có Id identity) để cập nhật LastMessageId và con trỏ đọc của người gửi.</summary>
    public void OnMessagePersisted(Message message)
    {
        if (LastMessageId is null || message.Id > LastMessageId)
        {
            LastMessageId = message.Id;
        }

        if (message.SenderParticipantId is { } senderId)
        {
            FindMember(senderId)?.MarkSent(message.Id);
        }
    }

    /// <summary>Thành viên đã thấy tới <paramref name="messageId"/> (vd. tin hệ thống do chính thao tác của họ tạo) → không tính chưa đọc.</summary>
    public void MarkSeenBy(long participantId, long messageId) => FindMember(participantId)?.MarkSent(messageId);

    public const string HiddenMessagePreview = "Tin nhắn đã bị ẩn";

    /// <summary>Admin ẩn tin: nếu là tin cuối thì xem trước đổi thành "Tin nhắn đã bị ẩn" (không lộ nội dung vi phạm).</summary>
    public bool OnMessageHidden(Message message)
    {
        if (message.ConversationId != Id || LastMessageId != message.Id)
        {
            return false;
        }

        LastMessagePreview = HiddenMessagePreview;
        return true;
    }

    public void Lock() => StatusId = ConversationStatus.Locked;

    public void Resolve() => StatusId = ConversationStatus.Resolved;

    public void Reopen() => StatusId = ConversationStatus.Open;

    public void AssignTo(long adminParticipantId) => AssignedAdminParticipantId = adminParticipantId;

    public void Unflag() => IsFlagged = false;

    public void SetContextTitle(string? title)
    {
        if (!string.IsNullOrWhiteSpace(title))
        {
            ContextTitle = title.Length <= 200 ? title : title[..200];
        }
    }

    /// <summary>
    /// Hội thoại hỗ trợ (D-043) và hội thoại 1-1 giữa hai người dùng (D-050): mở chat từ phòng / tòa nhà khác → đổi ngữ cảnh
    /// sang nơi đang xem (vẫn một hội thoại). Hội thoại 1-1 do admin mở giữ ngữ cảnh riêng.
    /// Không có ngữ cảnh mới (mở từ nút chung) → giữ nguyên. Trả true nếu có đổi.
    /// </summary>
    public bool SwitchContext(ConversationContext context)
    {
        if ((TypeId != ConversationType.Support && (TypeId != ConversationType.Direct || IsAdminShared))
            || context.TypeId == ContextType.None
            || (context.TypeId == ContextTypeId && string.Equals(context.Id, ContextId, StringComparison.Ordinal)))
        {
            return false;
        }

        ApplyContext(context);
        return true;
    }

    private void ApplyContext(ConversationContext context)
    {
        ContextTypeId = context.TypeId;
        ContextId = context.Id;
        SetContextTitle(context.Title);
    }
}
