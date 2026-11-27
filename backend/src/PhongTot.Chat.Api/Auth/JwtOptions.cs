namespace PhongTot.Chat.Api.Auth;

/// <summary>
/// Cấu hình "Jwt" — dùng chung JWT do SSO Phòng Tốt cấp (pfr-api: HS256, Issuer = Audience = https://phongtot.com).
/// MỘT scheme JwtBearer; nhiều issuer khai báo ở <see cref="Issuers"/> (gộp với <see cref="Issuer"/> thành ValidIssuers).
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>"HS256" (khóa bí mật dùng chung — <see cref="SigningKey"/>) hoặc "RS256" (JWKS từ <see cref="Authority"/>).</summary>
    public string Algorithm { get; set; } = "HS256";

    public string? Issuer { get; set; }

    public IList<string> Issuers { get; } = [];

    /// <summary>Rỗng → không kiểm tra audience.</summary>
    public string? Audience { get; set; }

    /// <summary>HS256: khóa bí mật (≥ 32 byte) — đặt bằng biến môi trường <c>Jwt__SigningKey</c>, KHÔNG ghi vào repo.</summary>
    public string? SigningKey { get; set; }

    /// <summary>RS256: URL authority có /.well-known/openid-configuration (JWKS).</summary>
    public string? Authority { get; set; }

    public bool RequireHttpsMetadata { get; set; } = true;

    public int ClockSkewSeconds { get; set; } = 30;

    /// <summary>
    /// Issuer của token chat cấp sau đăng nhập web (ADR-0023): chat nhận token SSO TRỰC TIẾP từ pfr-api (server ↔ server, HTTPS) rồi
    /// cấp token riêng (cùng claim người dùng / role) ký bằng <see cref="SigningKey"/> — không cần khóa SSO để kiểm token đó.
    /// </summary>
    public string WebLoginIssuer { get; set; } = "https://chat.phongtot.com/web-login";

    public bool IsRs256 => string.Equals(Algorithm, "RS256", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<string> AllIssuers()
    {
        var all = new List<string>();
        if (!string.IsNullOrWhiteSpace(Issuer))
        {
            all.Add(Issuer.Trim());
        }

        all.AddRange(Issuers.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim()));
        return all.Distinct(StringComparer.Ordinal).ToList();
    }
}
