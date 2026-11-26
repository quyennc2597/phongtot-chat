using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.IntegrationTests.Infrastructure;

/// <summary>
/// Sinh JWT HS256 giống token pfr-api (nameid, unique_name, given_name, roles = chuỗi JSON array, role) bằng khóa test.
/// Không có claim <c>app</c> → client gửi X-App-Type / ?app= như thật.
/// </summary>
public static class TestTokens
{
    /// <summary>Khóa ngẫu nhiên cho mỗi lần chạy test (không phải bí mật, không commit khóa cố định).</summary>
    public static readonly string SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    public const string Issuer = "https://phongtot.com";

    public static string Create(string userId, AppType app, string? name = null, TimeSpan? lifetime = null)
    {
        string[] roles = app switch
        {
            AppType.Broker => ["Agent"],
            AppType.Host => ["Owner"],
            AppType.Admin => ["Admin"],
            _ => [],
        };

        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["nameid"] = userId,
            ["unique_name"] = userId,
            ["given_name"] = name ?? $"IT {app}",
            ["roles"] = JsonSerializer.Serialize(roles),
        };
        if (roles.Length > 0)
        {
            claims["role"] = roles[0];
        }

        var now = DateTime.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Issuer,
            Claims = claims,
            IssuedAt = now.AddMinutes(-1),
            NotBefore = now.AddMinutes(-1),
            Expires = now.Add(lifetime ?? TimeSpan.FromHours(1)),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }
}
