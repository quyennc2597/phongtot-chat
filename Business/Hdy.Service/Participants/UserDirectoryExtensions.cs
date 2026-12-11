using Hdy.Service.Abstractions;

namespace Hdy.Service.Participants;

public static class UserDirectoryExtensions
{
    /// <summary>
    /// Tài khoản Phòng Tốt có vai trò <paramref name="appType"/> và đúng số điện thoại <paramref name="phone"/>
    /// (tìm bằng <see cref="IUserDirectory.SearchAsync"/> rồi so khớp CHÍNH XÁC sau khi chuẩn hoá — tìm kiếm của pfr-api là "chứa").
    /// Không có, hoặc nhiều hơn một tài khoản khác nhau trùng số → null (không đoán).
    /// </summary>
    public static async Task<UserProfile?> FindByPhoneAsync(this IUserDirectory directory, AppType appType, string phone, CancellationToken ct)
    {
        var key = ChatParticipant.CanonicalPhone(phone);
        if (key is null)
        {
            return null;
        }

        var hits = await directory.SearchAsync(appType, key, 10, ct);
        var matches = hits
            .Where(p => p.Apps.Contains(appType) && string.Equals(ChatParticipant.CanonicalPhone(p.Phone), key, StringComparison.Ordinal))
            .DistinctBy(p => p.UserId)
            .ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>
    /// Dự phòng khi <c>/User/GetProfile</c> không trả được hồ sơ: tìm theo từ khoá = UserName rồi chỉ nhận bản ghi
    /// có UserName trùng KHỚP CHÍNH XÁC (không phân biệt hoa thường) và có vai trò <paramref name="appType"/>. Nhiều tài khoản → null.
    /// </summary>
    public static async Task<UserProfile?> FindByUserNameAsync(this IUserDirectory directory, AppType appType, string userName, CancellationToken ct)
    {
        var name = userName.Trim();
        if (name.Length == 0)
        {
            return null;
        }

        var hits = await directory.SearchAsync(appType, name, 10, ct);
        var matches = hits
            .Where(p => p.Apps.Contains(appType) && string.Equals(p.UserName, name, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(p => p.UserId)
            .ToList();
        return matches.Count == 1 ? matches[0] : null;
    }
}
