using Hdy.Service.Common;
using Hdy.Service.Policies;

namespace Hdy.Service.Conversations;

/// <summary>
/// Thông tin phòng / tòa nhà mà hội thoại đang trao đổi, lấy trực tiếp từ pfr-api (qua <see cref="Abstractions.IRoomCatalog"/>, cache 5 phút).
/// Dùng cho cột "Phòng đang trao đổi" khi hội thoại chưa có tin thẻ phòng.
/// </summary>
public sealed record GetConversationRoomQuery(Guid ConversationId);

public sealed record ConversationRoomDto(
    string RoomId,
    string? BuildingId,
    string BuildingName,
    string? RoomTitle,
    string? Address,
    decimal? PriceFrom,
    int? AvailableRooms,
    string? ThumbUrl,
    IReadOnlyList<string> Tags,
    // PageUrl: link trang tòa nhà trên phongtot.com mà khách đã xem khi bấm chat (server dựng từ pfr-api). null = không có.
    string? PageUrl = null);

public sealed partial class ConversationService
{
    public async Task<Result<ConversationRoomDto>> GetRoomAsync(Actor actor, GetConversationRoomQuery query, CancellationToken ct)
    {
        var conversation = await conversations.GetByIdAsync(query.ConversationId, ct);
        if (conversation is null || !ChatPolicy.CanRead(actor, conversation))
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        if (string.IsNullOrWhiteSpace(conversation.ContextId) || conversation.ContextTypeId is not (ContextType.Room or ContextType.Building))
        {
            return Error.NotFound("Cuộc trò chuyện chưa gắn với phòng nào.");
        }

        var room = conversation.ContextTypeId == ContextType.Room
            ? await rooms.GetRoomAsync(conversation.ContextId, ct)
            : await rooms.GetBuildingAsync(conversation.ContextId, ct);
        if (room is null)
        {
            return Error.NotFound("Không lấy được thông tin phòng từ Phòng Tốt.");
        }

        return new ConversationRoomDto(room.Id, room.BuildingId, room.BuildingName, room.RoomTitle, room.Address, room.PriceFrom, room.AvailableRooms, room.ThumbUrl, room.Tags, room.PageUrl);
    }
}
