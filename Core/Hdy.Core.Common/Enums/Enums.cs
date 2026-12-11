namespace Hdy.Common.Enums;

/// <summary>Vai trò / app của người dùng trong hệ sinh thái Phòng Tốt.</summary>
public enum AppType : byte
{
    Customer = 1,
    Broker = 2,
    Host = 3,
    Admin = 4,
}

/// <summary>Loại mẫu tin (bảng MessageTemplates).</summary>
public enum TemplateKind : byte
{
    /// <summary>Mẫu tin admin dùng khi nhắn với tư cách Phòng Tốt Hỗ trợ (TargetAppTypeId = loại NGƯỜI NHẬN).</summary>
    AdminReply = 1,

    /// <summary>Câu hỏi gợi ý do admin đặt, hiện thành chip trên ô soạn tin (TargetAppTypeId = vai trò NGƯỜI THẤY; NULL = mọi vai trò).</summary>
    QuickQuestion = 2,

    /// <summary>Mẫu tin riêng của một người (môi giới / chủ nhà) — OwnerParticipantId.</summary>
    Personal = 3,

    /// <summary>
    /// Lời chào mở đầu hội thoại (hiện cho người mở chat, không lưu thành tin). OwnerParticipantId = lời chào riêng của môi giới / chủ nhà;
    /// NULL = lời chào mặc định admin đặt, TargetAppTypeId = bên chào (Admin = Phòng Tốt Hỗ trợ, Broker, Host).
    /// </summary>
    Greeting = 4,
}

public enum ConversationType : byte
{
    Direct = 1,
    Support = 2,
}

public enum ConversationStatus : byte
{
    Open = 1,
    Resolved = 2,
    Locked = 3,
}

public enum ContextType : byte
{
    None = 0,
    Room = 1,
    Building = 2,
    Appointment = 3,
    Deposit = 4,
}

public enum MessageType : byte
{
    Text = 1,
    Image = 2,
    Video = 3,
    File = 4,
    Location = 5,
    RoomCard = 6,
    Appointment = 7,
    Deposit = 8,
    System = 9,

    /// <summary>Cuộc gọi (D-052): bấm "Gọi" khi số điện thoại đang ẩn → ghi tin "Cuộc gọi nhỡ từ &lt;tên người gọi&gt;" (server đặt nội dung) vào hội thoại, báo người kia.</summary>
    Call = 10,
}

public enum MessageStatus : byte
{
    Sent = 1,
    HiddenByAdmin = 2,
    DeletedBySender = 3,
}

public enum ParticipantStatus : byte
{
    Active = 1,
    Restricted = 2,
    Banned = 3,
}

public enum AttachmentStatus : byte
{
    Pending = 1,
    Attached = 2,
    Deleted = 3,
}

public enum ReportReason : byte
{
    Spam = 1,
    Abusive = 2,
    Scam = 3,
    OffPlatformPayment = 4,
    Other = 5,
}

public enum ReportStatus : byte
{
    Open = 1,
    Resolved = 2,
    Rejected = 3,
}

public enum DevicePlatform : byte
{
    Ios = 1,
    Android = 2,
    Web = 3,
}

public enum BroadcastStatus : byte
{
    Scheduled = 1,
    Sending = 2,
    Sent = 3,
    Failed = 4,
}
