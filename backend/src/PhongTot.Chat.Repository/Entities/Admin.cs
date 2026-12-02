using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Exceptions;

namespace PhongTot.Chat.Repository.Entities;

/// <summary>Mẫu tin dùng nhanh cho admin.</summary>
public sealed class MessageTemplate : AuditableEntity
{
    private MessageTemplate()
    {
    }

    public int Id { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    /// <summary>NULL = dùng cho mọi loại người nhận.</summary>
    public AppType? TargetAppTypeId { get; private set; }

    public bool IsActive { get; private set; } = true;

    public int SortOrder { get; private set; }

    public TemplateKind TypeId { get; private set; } = TemplateKind.AdminReply;

    /// <summary>Chủ mẫu tin cá nhân (<see cref="TemplateKind.Personal"/>); NULL với mẫu của admin.</summary>
    public long? OwnerParticipantId { get; private set; }

    public static MessageTemplate Create(string title, string body, AppType? target, int sortOrder, TemplateKind kind = TemplateKind.AdminReply)
    {
        if (kind == TemplateKind.Personal)
        {
            throw new DomainException(DomainErrors.InvalidContent, "Mẫu tin cá nhân phải có người sở hữu.");
        }

        var template = new MessageTemplate { TypeId = kind };
        template.Update(title, body, target, true, sortOrder);
        return template;
    }

    /// <summary>Mẫu tin riêng (<see cref="TemplateKind.Personal"/>) hoặc lời chào riêng (<see cref="TemplateKind.Greeting"/>) của môi giới / chủ nhà.</summary>
    public static MessageTemplate CreatePersonal(long ownerParticipantId, string title, string body, int sortOrder, TemplateKind kind = TemplateKind.Personal)
    {
        if (ownerParticipantId <= 0 || kind is not (TemplateKind.Personal or TemplateKind.Greeting))
        {
            throw new DomainException(DomainErrors.InvalidContent, "Mẫu tin cá nhân phải có người sở hữu.");
        }

        var template = new MessageTemplate { TypeId = kind, OwnerParticipantId = ownerParticipantId };
        template.Update(title, body, null, true, sortOrder);
        return template;
    }

    public void Update(string title, string body, AppType? target, bool isActive, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
        {
            throw new DomainException(DomainErrors.InvalidContent, "Mẫu tin cần tiêu đề và nội dung.");
        }

        Title = title.Trim();
        Body = body.Trim();
        TargetAppTypeId = target;
        IsActive = isActive;
        SortOrder = sortOrder;
    }
}

/// <summary>Thông báo hàng loạt, gửi bằng job Hangfire.</summary>
public sealed class Broadcast : AuditableEntity
{
    private Broadcast()
    {
    }

    public long Id { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    /// <summary>Danh sách AppType, dạng "1,2,3".</summary>
    public string TargetAppTypeIds { get; private set; } = string.Empty;

    public DateTime ScheduledAt { get; private set; }

    public BroadcastStatus StatusId { get; private set; } = BroadcastStatus.Scheduled;

    public long CreatedByAdmin { get; private set; }

    public int SentCount { get; private set; }

    public IReadOnlyList<AppType> GetTargets() => TargetAppTypeIds
        .Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(s => (AppType)byte.Parse(s, System.Globalization.CultureInfo.InvariantCulture))
        .ToList();

    public static Broadcast Create(string title, string body, IReadOnlyCollection<AppType> targets, DateTime scheduledAt, long adminId)
    {
        if (targets.Count == 0 || targets.Contains(AppType.Admin))
        {
            throw new DomainException(DomainErrors.InvalidContent, "Đối tượng nhận không hợp lệ.");
        }

        return new Broadcast
        {
            Title = title.Trim(),
            Body = body.Trim(),
            TargetAppTypeIds = string.Join(',', targets.Distinct().Order().Select(t => ((byte)t).ToString(System.Globalization.CultureInfo.InvariantCulture))),
            ScheduledAt = scheduledAt,
            CreatedByAdmin = adminId,
        };
    }

    public void MarkSending() => StatusId = BroadcastStatus.Sending;

    public void MarkSent(int count)
    {
        StatusId = BroadcastStatus.Sent;
        SentCount = count;
    }

    public void MarkFailed() => StatusId = BroadcastStatus.Failed;
}

/// <summary>Nhật ký mọi thao tác admin (bắt buộc).</summary>
public sealed class AdminAuditLog : AuditableEntity
{
    private AdminAuditLog()
    {
    }

    public long Id { get; private set; }

    public long AdminParticipantId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string TargetType { get; private set; } = string.Empty;

    public string TargetId { get; private set; } = string.Empty;

    /// <summary>JSON bổ sung (lý do, giá trị cũ/mới). Không chứa nội dung tin nhắn.</summary>
    public string? Data { get; private set; }

    public static AdminAuditLog Create(long adminId, string action, string targetType, string targetId, string? dataJson, DateTime utcNow) => new()
    {
        AdminParticipantId = adminId,
        Action = action,
        TargetType = targetType,
        TargetId = targetId,
        Data = dataJson,
        CreatedDate = utcNow,
    };
}
