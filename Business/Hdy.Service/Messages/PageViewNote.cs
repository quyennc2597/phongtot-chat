using System.Text.Json;
using Hdy.Service.Common;
using Hdy.Service.Integrations.PhongTot;
using Hdy.Service.Policies;
using Microsoft.Extensions.Logging;

namespace Hdy.Service.Messages;

/// <summary>
/// "Khách đang xem: &lt;link&gt;" — trang phongtot.com mở chat kèm <c>?page=&lt;link trang đang xem&gt;</c> (lấy từ thanh địa chỉ trình duyệt).
/// Server chỉ nhận link http(s) thuộc <see cref="PhongTotOptions.PageHosts"/>, bỏ phần #, tối đa <see cref="PageViewUrl.MaxLength"/> ký tự.
/// </summary>
public sealed record NotePageViewCommand(Guid ConversationId, string? Url);

public static class PageViewUrl
{
    public const int MaxLength = 500;

    public static string? Normalize(string? url, IEnumerable<string> allowedHosts)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Length > MaxLength * 2)
        {
            return null;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        if (!allowedHosts.Any(h => string.Equals(h?.Trim(), uri.Host, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var clean = uri.GetLeftPart(UriPartial.Query);
        return clean.Length <= MaxLength ? clean : null;
    }
}

public sealed partial class MessageService
{

    /// <summary>
    /// Khách / môi giới / chủ nhà mở chat từ một trang phongtot.com → thêm tin hệ thống "Khách đang xem: …" / "Môi giới đang xem: …" / "Chủ nhà đang xem: …" (kèm payload <c>{"pageUrl"}</c>) cho môi giới / admin thấy.
    /// Chỉ khách là thành viên hội thoại. Tin cuối đã là cùng link → bỏ qua (mở lại chat nhiều lần không lặp). Không gửi push.
    /// Trả true nếu đã thêm tin.
    /// </summary>
    public async Task<Result<bool>> NotePageViewAsync(Actor actor, NotePageViewCommand command, IEnumerable<string> allowedHosts, CancellationToken ct)
    {
        // Vai trò nào gửi được và tiền tố tin: RoleProfile.PageViewPrefix.
        if (actor.Profile?.PageViewPrefix is not { } prefix)
        {
            return Error.Forbidden("policy_denied", "Vai trò này không gửi trang đang xem.");
        }

        var url = PageViewUrl.Normalize(command.Url, allowedHosts);
        if (url is null)
        {
            return Error.Validation("invalid_page_url", "Link trang không hợp lệ.");
        }

        var conversation = await conversations.GetByIdAsync(command.ConversationId, ct);
        if (conversation is null || !conversation.IsMember(actor.ParticipantId) || !ChatPolicy.CanRead(actor, conversation))
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        var lastPage = await messages.GetPageAsync(conversation.Id, null, 1, includeModeration: false, ct);
        var last = lastPage.Count > 0 ? lastPage[0] : null;
        if (last is { TypeId: MessageType.System } && string.Equals(PageUrlOf(last.Payload), url, StringComparison.Ordinal))
        {
            return false;
        }

        var label = string.IsNullOrWhiteSpace(conversation.ContextTitle) ? url : conversation.ContextTitle;
        var room = await PageViewRoomAsync(conversation, ct);
        var payload = JsonSerializer.Serialize(new PageViewPayload(url, room), _payloadJson);
        var outcome = await unitOfWork.ExecuteInTransactionAsync<SendOutcome?>(
            async token =>
            {
                unitOfWork.ClearTracking();
                var conv = await conversations.GetByIdAsync(command.ConversationId, token);
                if (conv is null)
                {
                    return null;
                }

                var note = Message.CreateSystem(conv.Id, prefix + label, clock.UtcNow, payload);
                conv.AddMessage(note, null);
                messages.Add(note);
                await unitOfWork.SaveChangesAsync(token);
                conv.OnMessagePersisted(note);
                conv.MarkSeenBy(actor.ParticipantId, note.Id);
                await unitOfWork.SaveChangesAsync(token);
                return new SendOutcome(note, null, conv, false);
            },
            ct);
        if (outcome is null)
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        await PublishRealtimeAsync(outcome.Conversation!, outcome.Message!, ct);
        return true;
    }

    private static readonly JsonSerializerOptions _payloadJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };


    /// <summary>Payload tin "Khách đang xem": link trang + ảnh chụp thông tin phòng / tòa nhà lúc khách bấm chat (để hiện thẻ nhỏ).</summary>
    private sealed record PageViewPayload(string PageUrl, PageViewRoom? Room);

    private sealed record PageViewRoom(
        string Id,
        string? BuildingId,
        string BuildingName,
        string? RoomTitle,
        string? Address,
        decimal? PriceFrom,
        int? AvailableRooms,
        string? ThumbUrl);

    /// <summary>Phòng / tòa nhà của ngữ cảnh hội thoại (pfr-api). Lỗi hoặc không có → null (tin vẫn được ghi, chỉ không có thẻ).</summary>
    private async Task<PageViewRoom?> PageViewRoomAsync(Conversation conversation, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(conversation.ContextId) || conversation.ContextTypeId is not (ContextType.Room or ContextType.Building))
        {
            return null;
        }

        try
        {
            var info = conversation.ContextTypeId == ContextType.Room
                ? await rooms.GetRoomAsync(conversation.ContextId, ct)
                : await rooms.GetBuildingAsync(conversation.ContextId, ct);
            return info is null
                ? null
                : new PageViewRoom(info.Id, info.BuildingId, info.BuildingName, info.RoomTitle, info.Address, info.PriceFrom, info.AvailableRooms, info.ThumbUrl);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogPageViewRoomFailed(logger, ex, conversation.Id);
            return null;
        }
    }

    [LoggerMessage(EventId = 2003, Level = LogLevel.Warning, Message = "Không lấy được phòng cho tin \"Khách đang xem\" (hội thoại {ConversationId})")]
    private static partial void LogPageViewRoomFailed(ILogger logger, Exception ex, Guid conversationId);

    private static string? PageUrlOf(string? payload)
    {
        if (string.IsNullOrEmpty(payload))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(payload);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("pageUrl", out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Phát realtime (không push) cho tin hệ thống.</summary>
    private async Task PublishRealtimeAsync(Conversation conversation, Message message, CancellationToken ct)
    {
        var memberIds = conversation.Members.Select(m => m.ParticipantId).ToList();
        try
        {
            var dto = await messages.GetDtoAsync(message.Id, includeModeration: false, ct);
            if (dto is not null)
            {
                await notifier.MessageCreatedAsync(dto, ct);
            }

            await notifier.ConversationUpdatedAsync(conversation.Id, memberIds, ct);
            if (conversation.TypeId == ConversationType.Support || conversation.IsAdminShared)
            {
                await notifier.AdminInboxUpdatedAsync(conversation.Id, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogRealtimeFailed(logger, ex, message.Id);
        }
    }
}
