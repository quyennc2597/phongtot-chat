using System.Text.Json;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.Service.Admin;

/// <summary>Tên thao tác ghi vào AdminAuditLogs.Action (ổn định, dùng để lọc báo cáo).</summary>
public static class AdminActions
{
    public const string StartConversation = "conversation.start";
    public const string ViewConversation = "conversation.view";
    public const string LockConversation = "conversation.lock";
    public const string UnlockConversation = "conversation.unlock";
    public const string ResolveConversation = "conversation.resolve";
    public const string ReopenConversation = "conversation.reopen";
    public const string AssignConversation = "conversation.assign";
    public const string HideMessage = "message.hide";
    public const string DismissFlag = "message.dismiss_flag";
    public const string MonitorRead = "monitor_read";
    public const string RestrictParticipant = "participant.status";
    public const string ResolveReport = "report.resolve";
    public const string CreateBroadcast = "broadcast.create";
    public const string CreateTemplate = "template.create";
    public const string UpdateTemplate = "template.update";
    public const string DeleteTemplate = "template.delete";
}

/// <summary>Loại đối tượng bị tác động (AdminAuditLogs.TargetType).</summary>
public static class AuditTargets
{
    public const string Conversation = "conversation";
    public const string Message = "message";
    public const string Participant = "participant";
    public const string Report = "report";
    public const string Broadcast = "broadcast";
    public const string Template = "template";
}

/// <summary>
/// Ghi AdminAuditLogs — MỌI thao tác admin đều phải gọi. Chỉ <c>Add</c> vào unit of work:
/// service gọi trước SaveChanges để nhật ký được lưu cùng transaction với thay đổi.
/// Không ghi nội dung tin nhắn vào Data.
/// </summary>
public sealed class AdminAuditWriter(IAdminRepository adminRepository, IClock clock)
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    public void Record(Actor admin, string action, string targetType, string targetId, object? data = null)
    {
        var json = data is null ? null : JsonSerializer.Serialize(data, data.GetType(), _jsonOptions);
        adminRepository.AddAuditLog(AdminAuditLog.Create(admin.ParticipantId, action, targetType, targetId, json, clock.UtcNow));
    }
}

/// <summary>Chặn người không phải admin ở tầng Service (phòng khi Api quên policy ChatAdmin).</summary>
public static class AdminGuard
{
    /// <summary>Thao tác kiểm duyệt / quản trị (<see cref="ChatPolicy.CanModerate"/>).</summary>
    public static Error? Check(Actor actor) =>
        ChatPolicy.CanModerate(actor) ? null : Error.Forbidden("admin_only", "Chỉ quản trị viên được thực hiện thao tác này.");

    /// <summary>Giám sát chỉ đọc (<see cref="ChatPolicy.CanMonitor"/>).</summary>
    public static Error? CheckMonitor(Actor actor) =>
        ChatPolicy.CanMonitor(actor) ? null : Error.Forbidden("admin_only", "Chỉ quản trị viên được giám sát hội thoại.");
}
