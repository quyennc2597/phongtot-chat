using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Chat.Auth;
using Chat.UnitTests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Chat.UnitTests.Api;

/// <summary>ADR-0023: token SSO nhận trực tiếp từ pfr-api → token chat (giữ người dùng / role, đổi issuer, ký khóa chat).</summary>
public sealed class WebLoginTokenIssuerTests
{
    private static readonly string _chatKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    private static readonly string _ssoKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    private static readonly DateTime _now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private sealed class Env : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = ".";

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private static string SsoToken(DateTime expires)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = "https://phongtot.com",
            Audience = "https://phongtot.com",
            Claims = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["nameid"] = "u-123",
                ["unique_name"] = "0912345678",
                ["given_name"] = "Nguyễn Văn A",
                ["roles"] = "[\"Agent\",\"Owner\"]",
            },
            IssuedAt = _now.AddMinutes(-5),
            NotBefore = _now.AddMinutes(-5),
            Expires = expires,
            // Khóa SSO KHÁC khóa chat — chat không cần biết khóa này.
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_ssoKey)), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }

    private static WebLoginTokenIssuer Create() =>
        new(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions { SigningKey = _chatKey, Audience = "https://phongtot.com", WebLoginIssuer = "https://chat.phongtot.com/web-login" }),
            Microsoft.Extensions.Options.Options.Create(new DevAuthOptions()),
            new ConfigurationBuilder().Build(),
            new Env(),
            new FakeClock(_now));

    [Fact]
    public async Task Giu_nguoi_dung_va_role_doi_issuer_ky_bang_khoa_chat()
    {
        var token = Create().Issue(SsoToken(_now.AddHours(2)));

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = "https://chat.phongtot.com/web-login",
            ValidAudience = "https://phongtot.com",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_chatKey)),
            ValidateLifetime = false,
        });

        result.IsValid.Should().BeTrue(result.Exception?.Message);
        var jwt = (JsonWebToken)result.SecurityToken;
        jwt.GetClaim("nameid").Value.Should().Be("u-123");
        jwt.GetClaim("unique_name").Value.Should().Be("0912345678");
        jwt.GetClaim("given_name").Value.Should().Be("Nguyễn Văn A");
        jwt.GetClaim("roles").Value.Should().Be("[\"Agent\",\"Owner\"]");
        jwt.ValidTo.Should().Be(_now.AddHours(2), "không kéo dài quá hạn token SSO");
    }

    [Fact]
    public void Han_toi_da_12_gio_du_token_SSO_dai_hon()
    {
        var token = Create().Issue(SsoToken(_now.AddDays(30)));

        new JsonWebTokenHandler().ReadJsonWebToken(token).ValidTo.Should().Be(_now.AddHours(12));
    }

    [Fact]
    public async Task Token_khach_chi_co_vai_tro_khach_thue_va_dung_han()
    {
        var token = Create().IssueGuest("guest-abc", "0912345678", "Khách 0912 345 678", TimeSpan.FromDays(30));

        token.Should().NotBeNull();
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = "https://chat.phongtot.com/web-login",
            ValidAudience = "https://phongtot.com",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_chatKey)),
            ValidateLifetime = false,
        });

        result.IsValid.Should().BeTrue(result.Exception?.Message);
        var jwt = (JsonWebToken)result.SecurityToken;
        jwt.GetClaim("sub").Value.Should().Be("guest-abc");
        jwt.GetClaim("app").Value.Should().Be("PFR", "khách chỉ được dùng vai trò khách thuê");
        jwt.GetClaim("guest").Value.Should().Be("1");
        jwt.GetClaim("phone_number").Value.Should().Be("0912345678");
        jwt.TryGetClaim("roles", out _).Should().BeFalse("khách không có role Phòng Tốt");
        jwt.ValidTo.Should().Be(_now.AddDays(30));
    }

    [Fact]
    public void RS256_khong_cap_token_khach()
    {
        var issuer = new WebLoginTokenIssuer(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions { Algorithm = "RS256", Authority = "https://sso.example", Audience = "https://phongtot.com" }),
            Microsoft.Extensions.Options.Options.Create(new DevAuthOptions()),
            new ConfigurationBuilder().Build(),
            new Env(),
            new FakeClock(_now));

        issuer.IssueGuest("guest-abc", "0912345678", "Khách", TimeSpan.FromDays(1)).Should().BeNull();
    }

    [Fact]
    public void Ghi_nho_khach_dung_so_cung_trinh_duyet_thi_lay_lai_khach_cu()
    {
        var issuer = Create();
        var cookie = issuer.RememberGuest("guest-abc", "0912345678", _now.AddDays(180));

        cookie.Should().NotBeNull();
        cookie.Should().NotContain("0912345678");
        issuer.RecallGuest(cookie, "0912345678").Should().Be("guest-abc");
    }

    [Fact]
    public void Ghi_nho_khach_nhap_so_khac_thi_la_khach_moi()
    {
        var issuer = Create();
        var cookie = issuer.RememberGuest("guest-abc", "0912345678", _now.AddDays(180));

        issuer.RecallGuest(cookie, "0987654321").Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1.guest-abc.9999999999")]
    [InlineData("v1.seed-admin.9999999999.xxx")]
    [InlineData("v2.guest-abc.9999999999.xxx")]
    public void Ghi_nho_khach_cookie_sai_thi_null(string? cookie)
    {
        Create().RecallGuest(cookie, "0912345678").Should().BeNull();
    }

    [Fact]
    public void Ghi_nho_khach_sua_ma_khach_hoac_het_han_thi_null()
    {
        var issuer = Create();
        var cookie = issuer.RememberGuest("guest-abc", "0912345678", _now.AddDays(180))!;
        var forged = cookie.Replace("guest-abc", "guest-xyz", StringComparison.Ordinal);
        var expired = issuer.RememberGuest("guest-abc", "0912345678", _now.AddMinutes(-1));

        issuer.RecallGuest(forged, "0912345678").Should().BeNull();
        issuer.RecallGuest(expired, "0912345678").Should().BeNull();
    }
}
