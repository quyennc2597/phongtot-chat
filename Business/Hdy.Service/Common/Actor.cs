
namespace Hdy.Service.Common;

/// <summary>
/// Người đang thực hiện thao tác (đã xác thực JWT và đã ánh xạ sang ChatParticipant).
/// Endpoint và Hub tạo Actor rồi truyền thẳng vào service.
/// </summary>
/// <param name="StatusId">Trạng thái tài khoản chat; Banned bị từ chối đọc/gửi (quyết định #27).</param>
public sealed record Actor(long ParticipantId, string UserId, AppType AppTypeId, string DisplayName, ParticipantStatus StatusId = ParticipantStatus.Active)
{
    public bool IsAdmin => AppTypeId == AppType.Admin;

    /// <summary>Cấu hình vai trò người dùng (<see cref="RoleProfiles"/>); <c>null</c> với admin — admin theo quy tắc riêng.</summary>
    public RoleProfile? Profile => RoleProfiles.Find(AppTypeId);

    /// <summary>Được xem số điện thoại ĐẦY ĐỦ của người cùng hội thoại (để bấm gọi / <c>nav:call</c>). Admin luôn thấy.</summary>
    public bool SeesFullPhone => IsAdmin || Profile?.SeesFullPhone == true;

    public bool IsBanned => StatusId == ParticipantStatus.Banned;
}

