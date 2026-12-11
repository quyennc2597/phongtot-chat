using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Chat.Endpoints;
using Hdy.Common.Enums;
using Hdy.Service.Abstractions;
using Hdy.Service.Common;
using Hdy.Service.Integrations.PhongTot;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Chat.Auth;

/// <summary>
/// CHỈ khi <see cref="DevAuthOptions.IsActive"/> (Development + DevAuth:Enabled + PhongTot:UseFake + khóa "DEV-ONLY-…"): <c>GET /dev/token?userId=&amp;app=&amp;name=&amp;userName=&amp;hours=</c> sinh JWT HS256 bằng khóa dev,
/// claim giống pfr-api (nameid, unique_name, given_name, roles = JSON array, role). Roles suy từ app:
/// customer → [], broker → ["Agent"], host → ["Owner"], admin → ["Admin"]. Thiếu name / userName → lấy của tài khoản seed cùng userId. Không thêm claim "app"
/// (giống token thật) → client phải gửi X-App-Type / ?app=.
/// </summary>
public static class DevTokenEndpoint
{
    public sealed record DevTokenResponse(string AccessToken, DateTime ExpiresAt, string UserId, string App);

    public static IEndpointRouteBuilder MapDevToken(this IEndpointRouteBuilder app)
    {
        app.MapGet("/dev/token", (string userId, string? app, string? name, string? userName, int? hours, IOptions<JwtOptions> options, IOptions<DevAuthOptions> devAuth, IClock clock) =>
            {
                if (string.IsNullOrWhiteSpace(userId) || userId.Length > 64)
                {
                    return ApiResults.Fail(StatusCodes.Status400BadRequest, "validation", "userId không hợp lệ.");
                }

                var appType = PhongTotApps.Parse(app) ?? AppType.Customer;

                // Không truyền tên → lấy của tài khoản seed; nếu không, claim tên = userId sẽ ghi đè tên hiển thị trong DB dev.
                var seed = FakePhongTotData.Users.FirstOrDefault(u => string.Equals(u.UserId, userId, StringComparison.OrdinalIgnoreCase));
                name ??= seed?.DisplayName;
                userName ??= seed?.UserName;
                var created = DevTokenFactory.Create(options.Value, devAuth.Value, clock, userId, userName, name, DevTokenFactory.RolesFor([appType]), hours ?? 12, seed?.Phone);
                return created is { } t
                    ? ApiResults.Ok(new DevTokenResponse(t.Token, t.ExpiresAt, userId, PhongTotApps.ToCode(appType)))
                    : ApiResults.Fail(StatusCodes.Status400BadRequest, "unsupported", "Dev token chỉ hỗ trợ HS256 với Jwt:SigningKey.");
            })
            .WithTags("Dev")
            .AllowAnonymous()
            .ExcludeFromDescription();
        return app;
    }
}

/// <summary>Sinh JWT dev (HS256, khóa DEV-ONLY) giống token pfr-api — dùng cho /dev/token và đăng nhập dev.</summary>
public static class DevTokenFactory
{
    /// <summary>App → role pfr-api: broker → Agent, host → Owner, admin → Admin (khách thuê không cần role).</summary>
    public static string[] RolesFor(IEnumerable<AppType> apps) =>
        apps.Select(a => a switch
            {
                AppType.Broker => "Agent",
                AppType.Host => "Owner",
                AppType.Admin => "Admin",
                _ => null,
            })
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    public static (string Token, DateTime ExpiresAt)? Create(
        JwtOptions jwt,
        DevAuthOptions devAuth,
        IClock clock,
        string userId,
        string? userName,
        string? name,
        string[] roles,
        int hours,
        string? phone = null)
    {
        if (jwt.IsRs256 || string.IsNullOrWhiteSpace(jwt.SigningKey))
        {
            return null;
        }

        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["nameid"] = userId,
            ["unique_name"] = string.IsNullOrWhiteSpace(userName) ? userId : userName,
            ["roles"] = JsonSerializer.Serialize(roles),
        };
        if (roles.Length > 0)
        {
            claims["role"] = roles[0];
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            claims["given_name"] = name;
        }

        // Token SSO thật có phone_number (pfr-api TokenClaimHelper đọc claim này).
        if (!string.IsNullOrWhiteSpace(phone))
        {
            claims["phone_number"] = phone;
        }

        var expires = clock.UtcNow.AddHours(Math.Clamp(hours, 1, 72));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = devAuth.Issuer,
            Audience = jwt.Audience,
            Claims = claims,
            IssuedAt = clock.UtcNow,
            NotBefore = clock.UtcNow.AddMinutes(-1),
            Expires = expires,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(),
        };
        return (new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor), expires);
    }
}
