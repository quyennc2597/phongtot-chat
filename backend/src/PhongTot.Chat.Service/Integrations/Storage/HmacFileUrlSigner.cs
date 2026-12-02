using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using PhongTot.Chat.Repository.Storage;
using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.Service.Integrations.Storage;

/// <summary>Khóa ký URL file — cấu hình <c>Files:UrlSigningKey</c> (biến môi trường <c>Files__UrlSigningKey</c>, ≥ 32 byte).</summary>
public sealed class FileSigningOptions
{
    public string UrlSigningKey { get; set; } = string.Empty;
}

/// <summary>
/// URL file có chữ ký: <c>/files/{key}?p={participantId}&amp;exp={unixSeconds}&amp;sig={hmac}&amp;dl=1</c>.
/// sig = base64url(HMAC-SHA256(key|p|exp|dl)). Mặc định hạn 15 phút. So sánh hằng thời gian.
/// </summary>
public sealed class HmacFileUrlSigner : IFileUrlSigner
{
    public const int MinKeyBytes = 32;
    private static readonly TimeSpan _fallbackLifetime = TimeSpan.FromMinutes(15);

    private readonly byte[] _key;
    private readonly string _baseUrl;
    private readonly IClock _clock;
    private readonly TimeSpan _defaultLifetime;

    public HmacFileUrlSigner(IOptions<StorageOptions> options, IOptions<FileSigningOptions> signing, IOptions<Files.FileOptions> fileOptions, IClock clock)
    {
        _key = Encoding.UTF8.GetBytes(signing.Value.UrlSigningKey ?? string.Empty);
        if (_key.Length < MinKeyBytes)
        {
            throw new InvalidOperationException($"Files:UrlSigningKey phải dài ít nhất {MinKeyBytes} byte.");
        }

        _baseUrl = (options.Value.PublicBaseUrl ?? string.Empty).TrimEnd('/');
        _clock = clock;
        _defaultLifetime = fileOptions.Value.SignedUrlMinutes > 0 ? TimeSpan.FromMinutes(fileOptions.Value.SignedUrlMinutes) : _fallbackLifetime;
    }

    public string CreateSignedUrl(string key, long participantId, bool download, TimeSpan? lifetime = null)
    {
        var exp = new DateTimeOffset(_clock.UtcNow.Add(lifetime ?? _defaultLifetime)).ToUnixTimeSeconds();
        var sig = Sign(key, participantId, exp, download);
        var url = string.Create(CultureInfo.InvariantCulture, $"{_baseUrl}/files/{key}?p={participantId}&exp={exp}&sig={sig}");
        return download ? url + "&dl=1" : url;
    }

    public bool Validate(string key, long participantId, long exp, string sig, bool download)
    {
        if (string.IsNullOrEmpty(sig) || sig.Length > 100 || participantId <= 0)
        {
            return false;
        }

        if (exp < new DateTimeOffset(_clock.UtcNow).ToUnixTimeSeconds())
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(Sign(key, participantId, exp, download));
        var actual = Encoding.ASCII.GetBytes(sig);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private string Sign(string key, long participantId, long exp, bool download)
    {
        var payload = string.Create(CultureInfo.InvariantCulture, $"{key}|{participantId}|{exp}|{(download ? 1 : 0)}");
        var mac = HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(payload));
        return Convert.ToBase64String(mac).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
