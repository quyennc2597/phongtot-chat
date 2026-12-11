using Hdy.Common.Enums;

namespace Hdy.Dto.Models;

/// <summary>Người nhận tìm được (admin "Nhắn tin mới"). ParticipantId = null nếu chưa từng vào chat (chỉ có ở pfr-api).</summary>
public sealed record ParticipantDto
{
    public long? ParticipantId { get; init; }

    public string UserId { get; init; } = string.Empty;

    /// <summary>Tên đăng nhập pfr-api (unique_name), nếu biết.</summary>
    public string? UserName { get; init; }

    public AppType AppTypeId { get; init; }

    public string DisplayName { get; init; } = string.Empty;

    public string? AvatarUrl { get; init; }

    public string? PhoneMasked { get; init; }

    /// <summary>Số điện thoại đầy đủ (API chỉ dành cho admin).</summary>
    public string? Phone { get; init; }

    public string? Description { get; init; }

    public ParticipantStatus StatusId { get; init; } = ParticipantStatus.Active;
}
