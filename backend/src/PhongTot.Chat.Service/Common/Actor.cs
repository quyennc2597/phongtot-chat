
namespace PhongTot.Chat.Service.Common;

/// <summary>
/// Người đang thực hiện thao tác (đã xác thực JWT và đã ánh xạ sang ChatParticipant).
/// Endpoint và Hub tạo Actor rồi truyền thẳng vào service.
/// </summary>
/// <param name="StatusId">Trạng thái tài khoản chat; Banned bị từ chối đọc/gửi (quyết định #27).</param>
public sealed record Actor(long ParticipantId, string UserId, AppType AppTypeId, string DisplayName, ParticipantStatus StatusId = ParticipantStatus.Active)
{
    public bool IsAdmin => AppTypeId == AppType.Admin;

    public bool IsBanned => StatusId == ParticipantStatus.Banned;
}

