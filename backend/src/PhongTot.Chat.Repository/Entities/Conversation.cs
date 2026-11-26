using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Exceptions;
using PhongTot.Chat.Repository.ValueObjects;

namespace PhongTot.Chat.Repository.Entities;

/// <summary>Hội thoại 1-1 (Direct) hoặc hội thoại hỗ trợ (Support). Không có chat nhóm.</summary>
public sealed class Conversation
{
    private readonly List<ConversationMember> _members = [];

    private Conversation()
    {
    }

    public Guid Id { get; private set; }

    public ConversationType Type { get; private set; }

    public string? PairKey { get; private set; }

    public ContextType ContextType { get; private set; }

    public string? ContextId { get; private set; }

    public string? ContextTitle { get; private set; }

    public long CreatedByParticipantId { get; private set; }

    public long? AssignedAdminParticipantId { get; private set; }

    public ConversationStatus Status { get; private set; } = ConversationStatus.Open;

    public long? LastMessageId { get; private set; }

    public DateTime? LastMessageAt { get; private set; }

    public string? LastMessagePreview { get; private set; }

    public bool IsFlagged { get; private set; }

    public DateTime CreatedAt { get; private set; }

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
            : ValueObjects.PairKey.Create(creator.Id, target.Id, context);
        var conversation = new Conversation
        {
            Id = SequentialGuid.Create(utcNow),
            Type = ConversationType.Direct,
            PairKey = pairKey.Value,
            CreatedByParticipantId = creator.Id,
            AssignedAdminParticipantId = creator.IsAdmin ? creator.Id : null,
            CreatedAt = utcNow,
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
            Type = ConversationType.Support,
            PairKey = null,
            CreatedByParticipantId = requester.Id,
            CreatedAt = utcNow,
        };
        conversation.ApplyContext(context);
        conversation._members.Add(ConversationMember.Create(requester.Id, utcNow));
        return conversation;
    }

    /// <summary>
    /// Hội thoại 1-1 do admin mở là của chung đội admin: admin khác được gửi vào (đứng tên "Phòng Tốt Hỗ trợ")
    /// nhưng KHÔNG được thêm làm thành viên (Direct luôn đúng 2 thành viên).
    /// </summary>
    public bool IsAdminShared => Type == ConversationType.Direct && AssignedAdminParticipantId is not null;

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

        if (Type == ConversationType.Direct)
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
        if (Status == ConversationStatus.Locked && message.Type != MessageType.System)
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

        if (Status == ConversationStatus.Resolved && sender is { IsAdmin: false })
        {
            Status = ConversationStatus.Open;
        }

        LastMessageAt = message.CreatedAt;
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

    public void Lock() => Status = ConversationStatus.Locked;

    public void Resolve() => Status = ConversationStatus.Resolved;

    public void Reopen() => Status = ConversationStatus.Open;

    public void AssignTo(long adminParticipantId) => AssignedAdminParticipantId = adminParticipantId;

    public void Unflag() => IsFlagged = false;

    public void SetContextTitle(string? title)
    {
        if (!string.IsNullOrWhiteSpace(title))
        {
            ContextTitle = title.Length <= 200 ? title : title[..200];
        }
    }

    private void ApplyContext(ConversationContext context)
    {
        ContextType = context.Type;
        ContextId = context.Id;
        SetContextTitle(context.Title);
    }
}
