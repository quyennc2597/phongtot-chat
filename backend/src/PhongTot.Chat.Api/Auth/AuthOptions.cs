namespace PhongTot.Chat.Api.Auth;

/// <summary>Cấu hình "Auth" — phân quyền chat (khác pfr-api).</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Role pfr-api được dùng app Admin của chat (quyết định #28; mặc định Admin, Manager — chờ Q-04).</summary>
    public IList<string> AdminRoles { get; } = [];

    public IReadOnlyCollection<string> EffectiveAdminRoles() =>
        AdminRoles.Count == 0 ? ChatIdentityReader.DefaultAdminRoles : AdminRoles.Where(r => !string.IsNullOrWhiteSpace(r)).ToList();
}

/// <summary>
/// Cấu hình "DevAuth" — <c>/dev/token</c> (S-01, quyết định #26). Chỉ bật khi ĐỒNG THỜI: môi trường Development,
/// <c>DevAuth:Enabled=true</c>, <c>PhongTot:UseFake=true</c> và <c>Jwt:SigningKey</c> bắt đầu bằng <c>DEV-ONLY-</c>.
/// Token dev dùng issuer riêng (<see cref="Issuer"/>) → pfr-api không chấp nhận.
/// </summary>
public sealed class DevAuthOptions
{
    public const string SectionName = "DevAuth";
    public const string RequiredKeyPrefix = "DEV-ONLY-";

    public bool Enabled { get; set; }

    public string Issuer { get; set; } = "https://dev.chat.phongtot.local";

    public static bool IsActive(IConfiguration configuration, IHostEnvironment environment) =>
        environment.IsDevelopment()
        && configuration.GetValue("DevAuth:Enabled", false)
        && configuration.GetValue("PhongTot:UseFake", false)
        && (configuration["Jwt:SigningKey"] ?? string.Empty).StartsWith(RequiredKeyPrefix, StringComparison.Ordinal)
        && !string.Equals(configuration["Jwt:Algorithm"], "RS256", StringComparison.OrdinalIgnoreCase);
}
