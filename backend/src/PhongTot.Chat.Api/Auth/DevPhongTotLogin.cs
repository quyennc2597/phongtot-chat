using Microsoft.Extensions.Options;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Integrations.PhongTot;

namespace PhongTot.Chat.Api.Auth;

/// <summary>Dùng dữ liệu giả (PhongTot:UseFake) mà DevAuth không bật → không có nơi đăng nhập.</summary>
public sealed class UnavailablePhongTotLogin : IPhongTotLogin
{
    public Task<Result<string>> LoginAsync(string userName, string password, CancellationToken ct) =>
        Task.FromResult<Result<string>>(Error.Unavailable("login_unavailable", "Chưa cấu hình đăng nhập Phòng Tốt (PhongTot:ApiBaseUrl)."));
}

/// <summary>
/// Đăng nhập GIẢ LẬP cho Development (chỉ đăng ký khi <see cref="DevAuthOptions.IsActive"/>): thay pfr-api <c>/User/Login</c>
/// bằng tài khoản seed (<see cref="FakePhongTotData.Users"/>) — tên đăng nhập, số điện thoại hoặc userId; mật khẩu bất kỳ
/// (giống /dev/token: môi trường dev vốn đã cho tự cấp token). Token ký bằng khóa DEV-ONLY, roles theo vai trò seed
/// (vd. "quocbao" = Agent + Owner → được chọn Môi giới / Chủ nhà / Khách thuê).
/// </summary>
public sealed class DevPhongTotLogin(IOptions<JwtOptions> jwt, IOptions<DevAuthOptions> devAuth, IClock clock) : IPhongTotLogin
{
    public Task<Result<string>> LoginAsync(string userName, string password, CancellationToken ct)
    {
        var key = userName.Trim();
        var user = FakePhongTotData.Users.FirstOrDefault(u =>
            string.Equals(u.UserName, key, StringComparison.OrdinalIgnoreCase)
            || string.Equals(u.UserId, key, StringComparison.OrdinalIgnoreCase)
            || (u.Phone is not null && string.Equals(u.Phone, key, StringComparison.Ordinal)));
        if (user is null || string.IsNullOrEmpty(password))
        {
            return Task.FromResult<Result<string>>(Error.Validation("invalid_credentials", "Không tìm thấy tài khoản trên hệ thống"));
        }

        var created = DevTokenFactory.Create(jwt.Value, devAuth.Value, clock, user.UserId, user.UserName, user.DisplayName, DevTokenFactory.RolesFor(user.Apps), 12);
        return Task.FromResult<Result<string>>(created is { } t
            ? t.Token
            : Error.Unavailable("login_unavailable", "Dev login chỉ hỗ trợ HS256 với Jwt:SigningKey."));
    }
}
