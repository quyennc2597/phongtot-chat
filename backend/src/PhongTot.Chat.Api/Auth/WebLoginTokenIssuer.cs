using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.Api.Auth;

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

        var issuer = DevAuthOptions.IsActive(configuration, environment) ? devAuth.Value.Issuer : options.WebLoginIssuer;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = options.Audience,
            Claims = claims,
            IssuedAt = now,
            NotBefore = now.AddMinutes(-1),
            Expires = expires,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }
}
