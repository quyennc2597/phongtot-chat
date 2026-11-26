namespace PhongTot.Chat.Repository.Enums;

/// <summary>Vai trò / app của người dùng trong hệ sinh thái Phòng Tốt.</summary>
public enum AppType : byte
{
    Customer = 1,
    Broker = 2,
    Host = 3,
    Admin = 4,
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
