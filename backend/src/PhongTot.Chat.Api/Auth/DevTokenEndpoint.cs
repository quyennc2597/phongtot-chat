using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Api.Auth;

/// <summary>
/// CHỈ khi <see cref="DevAuthOptions.IsActive"/> (Development + DevAuth:Enabled + PhongTot:UseFake + khóa "DEV-ONLY-…"): <c>GET /dev/token?userId=&amp;app=&amp;name=&amp;userName=&amp;hours=</c> sinh JWT HS256 bằng khóa dev,
/// claim giống pfr-api (nameid, unique_name, given_name, roles = JSON array, role). Roles suy từ app:
/// customer → [], broker → ["Agent"], host → ["Owner"], admin → ["Admin"]. Không thêm claim "app"
/// (giống token thật) → client phải gửi X-App-Type / ?app=.
/// </summary>
public static class DevTokenEndpoint
{
    public sealed record DevTokenResponse(string AccessToken, DateTime ExpiresAt, string UserId, string App);

    public static IEndpointRouteBuilder MapDevToken(this IEndpointRouteBuilder app)
    {
        app.MapGet("/dev/token", (string userId, string? app, string? name, string? userName, int? hours, IOptions<JwtOptions> options, IOptions<DevAuthOptions> devAuth, IClock clock) =>
            {
                var jwt = options.Value;
                if (jwt.IsRs256 || string.IsNullOrWhiteSpace(jwt.SigningKey))
                {
                    return Results.Problem("Dev token chỉ hỗ trợ HS256 với Jwt:SigningKey.", statusCode: 400);
                }

                if (string.IsNullOrWhiteSpace(userId) || userId.Length > 64)
                {
                    return Results.Problem("userId không hợp lệ.", statusCode: 400);
                }

                var appType = PhongTotApps.Parse(app) ?? AppType.Customer;
                string[] roles = appType switch
                {
                    AppType.Broker => ["Agent"],
                    AppType.Host => ["Owner"],
                    AppType.Admin => ["Admin"],
                    _ => [],
                };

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

                var expires = clock.UtcNow.AddHours(Math.Clamp(hours ?? 12, 1, 72));
                var descriptor = new SecurityTokenDescriptor
                {
                    Issuer = devAuth.Value.Issuer,
                    Audience = jwt.Audience,
                    Claims = claims,
                    IssuedAt = clock.UtcNow,
                    NotBefore = clock.UtcNow.AddMinutes(-1),
                    Expires = expires,
                    SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)), SecurityAlgorithms.HmacSha256),
                    Subject = new ClaimsIdentity(),
                };
                var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
                return Results.Ok(new DevTokenResponse(token, expires, userId, PhongTotApps.ToCode(appType)));
            })
            .WithTags("Dev")
            .AllowAnonymous()
            .ExcludeFromDescription();
        return app;
    }
}
