
namespace PhongTot.Chat.Service.Common;

/// <summary>
/// Người đang thực hiện thao tác (đã xác thực JWT và đã ánh xạ sang ChatParticipant).
/// Endpoint và Hub tạo Actor rồi truyền thẳng vào service.
/// </summary>
/// <param name="Status">Trạng thái tài khoản chat; Banned bị từ chối đọc/gửi (quyết định #27).</param>
public sealed record Actor(long ParticipantId, string UserId, AppType AppType, string DisplayName, ParticipantStatus Status = ParticipantStatus.Active)
{
    public bool IsAdmin => AppType == AppType.Admin;

    public bool IsBanned => Status == ParticipantStatus.Banned;
}

