using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Hdy.Service.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Chat.Auth;

/// <summary>
/// ADR-0023 — đổi token SSO (chat vừa nhận TRỰC TIẾP từ pfr-api <c>/User/Login</c>, server ↔ server qua HTTPS) lấy token CHAT:
/// giữ nguyên claim người dùng / role (nameid, unique_name, given_name, roles, role, phone…), issuer = <see cref="JwtOptions.WebLoginIssuer"/>
/// (dev: issuer DevAuth), audience = <c>Jwt:Audience</c>, ký bằng <c>Jwt:SigningKey</c>, hết hạn = min(hạn SSO, 12 giờ).
/// Không đọc chữ ký SSO: nguồn token đã đáng tin (do chính server gọi pfr-api) → chat không cần khóa SSO để đăng nhập web.
/// RS256 (không có khóa riêng để ký) → trả nguyên token SSO.
/// </summary>
public sealed class WebLoginTokenIssuer(IOptions<JwtOptions> jwt, IOptions<DevAuthOptions> devAuth, IConfiguration configuration, IHostEnvironment environment, IClock clock)
{
    private static readonly HashSet<string> _registered = new(StringComparer.Ordinal) { "iss", "aud", "exp", "nbf", "iat" };
    private static readonly TimeSpan _maxLifetime = TimeSpan.FromHours(12);

    public string Issue(string ssoToken)
    {
        var options = jwt.Value;
        if (options.IsRs256 || string.IsNullOrWhiteSpace(options.SigningKey))
        {
            return ssoToken;
        }

        var sso = new JsonWebTokenHandler().ReadJsonWebToken(ssoToken);
        var claims = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var group in sso.Claims.Where(c => !_registered.Contains(c.Type)).GroupBy(c => c.Type, StringComparer.Ordinal))
        {
            var values = group.Select(c => c.Value).ToArray();
            claims[group.Key] = values.Length == 1 ? values[0] : values;
        }

        var now = clock.UtcNow;
        var expires = now + _maxLifetime;
        if (sso.ValidTo != DateTime.MinValue && sso.ValidTo < expires)
        {
            expires = sso.ValidTo;
        }

        return Sign(claims, now, expires);
    }

    /// <summary>
    /// ADR-0027 — token cho KHÁCH chỉ nhập số điện thoại: danh tính mới <c>guest-…</c> (không phải tài khoản Phòng Tốt),
    /// claim <c>app=PFR</c> (chỉ dùng vai trò khách thuê), <c>guest=1</c>, tên + SĐT để môi giới / hỗ trợ liên hệ lại.
    /// RS256 (chat không có khóa riêng để ký) → null: không hỗ trợ chat khách.
    /// </summary>
    public string? IssueGuest(string userId, string phone, string displayName, TimeSpan lifetime)
    {
        var options = jwt.Value;
        if (options.IsRs256 || string.IsNullOrWhiteSpace(options.SigningKey))
        {
            return null;
        }

        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["sub"] = userId,
            ["name"] = displayName,
            ["phone_number"] = phone,
            ["app"] = "PFR",
            ["guest"] = "1",
        };
        var now = clock.UtcNow;
        return Sign(claims, now, now + lifetime);
    }

    /// <summary>
    /// Giá trị cookie "ghi nhớ khách": <c>v1.&lt;userId&gt;.&lt;hạn unix&gt;.&lt;HMAC&gt;</c>. HMAC (khóa <c>Jwt:SigningKey</c>, tách miền) gồm cả SĐT
    /// nhưng cookie KHÔNG chứa SĐT → chỉ nhập đúng số cũ trên trình duyệt này mới lấy lại được khách cũ. Không ký được → null.
    /// </summary>
    public string? RememberGuest(string userId, string phone, DateTime expiresUtc)
    {
        var exp = new DateTimeOffset(DateTime.SpecifyKind(expiresUtc, DateTimeKind.Utc)).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var mac = GuestMac(userId, phone, exp);
        return mac is null ? null : $"v1.{userId}.{exp}.{mac}";
    }

    /// <summary>Khách cũ từ cookie "ghi nhớ khách" nếu chữ ký đúng với SĐT vừa nhập và chưa hết hạn; ngược lại null (→ khách mới).</summary>
    public string? RecallGuest(string? cookie, string phone)
    {
        var parts = cookie?.Split('.');
        if (parts is not { Length: 4 } || !string.Equals(parts[0], "v1", StringComparison.Ordinal)
            || !parts[1].StartsWith(GuestIdentity.UserIdPrefix, StringComparison.Ordinal) || parts[1].Length > 64
            || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var exp)
            || DateTimeOffset.FromUnixTimeSeconds(Math.Min(exp, 253402300799)).UtcDateTime <= clock.UtcNow)
        {
            return null;
        }

        var expected = GuestMac(parts[1], phone, parts[2]);
        return expected is not null && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(parts[3]))
            ? parts[1]
            : null;
    }

    private string? GuestMac(string userId, string phone, string exp)
    {
        var options = jwt.Value;
        if (options.IsRs256 || string.IsNullOrWhiteSpace(options.SigningKey))
        {
            return null;
        }

        var data = Encoding.UTF8.GetBytes($"pt-chat-guest-remember|v1|{userId}|{phone}|{exp}");
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.SigningKey), data);
        return Base64UrlEncoder.Encode(mac);
    }

    private string Sign(Dictionary<string, object> claims, DateTime now, DateTime expires)
    {
        var options = jwt.Value;
        var issuer = DevAuthOptions.IsActive(configuration, environment) ? devAuth.Value.Issuer : options.WebLoginIssuer;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = options.Audience,
            Claims = claims,
            IssuedAt = now,
            NotBefore = now.AddMinutes(-1),
            Expires = expires,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey!)), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }
}
