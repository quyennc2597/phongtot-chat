using System.Text.Json;
using Hdy.Common.Enums;

namespace Chat.Endpoints;

/// <summary>
/// Gửi tin (Hub SendMessage và REST POST /api/conversations/{id}/messages). Payload là JSON object theo loại tin.
/// <c>ReplyToMessageId</c> (tuỳ chọn): trả lời một tin cùng hội thoại.
/// </summary>
public sealed record SendMessageRequest(Guid ConversationId, Guid ClientMsgId, MessageType TypeId, string? Content, JsonElement? Payload, long? ReplyToMessageId = null)
{
    /// <summary>Payload object → chuỗi JSON lưu DB; chấp nhận cả chuỗi JSON.</summary>
    public string? PayloadJson() => Payload switch
    {
        null => null,
        { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
        { ValueKind: JsonValueKind.String } p => p.GetString(),
        { } p => p.GetRawText(),
    };
}

public sealed record MarkReadRequest(long LastMessageId);

/// <summary>Link trang phongtot.com khách đang xem khi mở chat.</summary>
public sealed record PageViewRequest(string? Url);

public sealed record ReportRequest(ReportReason Reason, string? Note);

public sealed record SignFilesRequest(IReadOnlyList<string> Keys);

public sealed record UnregisterDeviceRequest(string Token);

public sealed record HideMessageRequest(string? Reason);

public sealed record LockRequest(bool Locked = true, string? Reason = null);

public sealed record ResolveRequest(bool Resolved = true, bool Unflag = false);

public sealed record AssignRequest(long? AdminParticipantId);

public sealed record RestrictRequest(ParticipantStatus StatusId, string? Reason, bool ForceLogout = false);

public sealed record ResolveReportRequest(bool Accepted, bool HideMessage = false);

/// <summary>Mẫu tin admin (TypeId = AdminReply, mặc định) hoặc câu hỏi gợi ý (TypeId = QuickQuestion — TargetAppTypeId = vai trò người THẤY).</summary>
public sealed record TemplateRequest(string Title, string Body, AppType? TargetAppTypeId, bool IsActive = true, int SortOrder = 0, TemplateKind? TypeId = null);

/// <summary>Lời chào riêng của môi giới / chủ nhà (rỗng = dùng lời chào mặc định của admin).</summary>
public sealed record GreetingRequest(string? Text);

/// <summary>Mẫu tin cá nhân của môi giới / chủ nhà.</summary>
public sealed record MyTemplateRequest(string Title, string Body, int SortOrder = 0);
