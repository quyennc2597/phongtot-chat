using Chat.UnitTests.TestSupport;
using Hdy.Repository.Storage;
using Hdy.Service.Integrations.Storage;
using Microsoft.AspNetCore.WebUtilities;
using FileOptions = Hdy.Service.Files.FileOptions;

namespace Chat.UnitTests.Infrastructure;

/// <summary>URL file ký HMAC gắn participant (ADR-0006, US-033).</summary>
public sealed class HmacFileUrlSignerTests
{
    private const string Key = "chat/2026/11/19/0f8fad5bd9cb469fa16570867728950e/7c9e6679742540de944be07fc1f90ae7_1795000000000.jpg";
    private readonly FakeClock _clock = new(new DateTime(2026, 11, 19, 8, 0, 0, DateTimeKind.Utc));

    private HmacFileUrlSigner Signer(string signingKey = "unit-test-signing-key-0123456789-abcdef") =>
        new(
            Microsoft.Extensions.Options.Options.Create(new StorageOptions()),
            Microsoft.Extensions.Options.Options.Create(new FileSigningOptions { UrlSigningKey = signingKey }),
            Microsoft.Extensions.Options.Options.Create(new FileOptions()),
            _clock);

    private static (string Path, long P, long Exp, string Sig, bool Dl) Parse(string url)
    {
        var q = url.IndexOf('?', StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(url[q..]);
        return (url[..q], long.Parse(query["p"]!, System.Globalization.CultureInfo.InvariantCulture), long.Parse(query["exp"]!, System.Globalization.CultureInfo.InvariantCulture), query["sig"]!, query.ContainsKey("dl"));
    }

    [Fact]
    public void Chu_ky_hop_le_va_URL_dung_dinh_dang()
    {
        var signer = Signer();
        var url = signer.CreateSignedUrl(Key, 42, download: false);
        var (path, p, exp, sig, dl) = Parse(url);

        path.Should().Be("/files/" + Key);
        p.Should().Be(42);
        dl.Should().BeFalse();
        exp.Should().Be(new DateTimeOffset(_clock.UtcNow.AddMinutes(15)).ToUnixTimeSeconds(), "hạn mặc định 15 phút");
        signer.Validate(Key, p, exp, sig, download: false).Should().BeTrue();
    }

    [Fact]
    public void Doi_participant_thi_sai_chu_ky()
    {
        var signer = Signer();
        var (_, _, exp, sig, _) = Parse(signer.CreateSignedUrl(Key, 42, download: false));
        signer.Validate(Key, 43, exp, sig, download: false).Should().BeFalse();
    }

    [Fact]
    public void Doi_dl_exp_hoac_key_thi_sai_chu_ky()
    {
        var signer = Signer();
        var (_, p, exp, sig, _) = Parse(signer.CreateSignedUrl(Key, 42, download: false));
        signer.Validate(Key, p, exp, sig, download: true).Should().BeFalse();
        signer.Validate(Key, p, exp + 3600, sig, download: false).Should().BeFalse();
        signer.Validate(Key.Replace(".jpg", ".png", StringComparison.Ordinal), p, exp, sig, download: false).Should().BeFalse();
        signer.Validate(Key, p, exp, sig + "A", download: false).Should().BeFalse();
        signer.Validate(Key, p, exp, string.Empty, download: false).Should().BeFalse();
        signer.Validate(Key, 0, exp, sig, download: false).Should().BeFalse();
    }

    [Fact]
    public void Het_han_thi_tu_choi()
    {
        var signer = Signer();
        var (_, p, exp, sig, _) = Parse(signer.CreateSignedUrl(Key, 42, download: true));
        _clock.UtcNow = _clock.UtcNow.AddMinutes(16);
        signer.Validate(Key, p, exp, sig, download: true).Should().BeFalse();
    }

    [Fact]
    public void Khoa_khac_thi_chu_ky_khong_dung_duoc()
    {
        var (_, p, exp, sig, _) = Parse(Signer().CreateSignedUrl(Key, 42, download: false));
        Signer("another-signing-key-0123456789-abcdef!!").Validate(Key, p, exp, sig, download: false).Should().BeFalse();
    }

    [Fact]
    public void Khoa_ngan_hon_32_byte_thi_khong_khoi_dong()
    {
        var act = () => Signer("short");
        act.Should().Throw<InvalidOperationException>();
    }
}
