using System.Text.RegularExpressions;

namespace Hdy.Service.Integrations.PhongTot;

/// <summary>
/// Dựng link trang tòa nhà trên phongtot.com từ trường <c>Url</c> của pfr-api.
/// pfr-api lưu slug tương đối ("cho-thue-phong-tro-hn/quan-cau-giay/timehouse-...-tn4415"), có nơi trả sẵn "https://phongtot.com/...".
/// Chỉ nhận link thuộc đúng gốc <c>PhongTot:WebBaseUrl</c>; còn lại → null (không đưa link lạ vào khung chat).
/// </summary>
public static partial class PhongTotPageUrl
{
    private const int MaxLength = 300;

    public static string? From(string? webBaseUrl, string? url)
    {
        if (string.IsNullOrWhiteSpace(webBaseUrl) || string.IsNullOrWhiteSpace(url) || url.Length > MaxLength)
        {
            return null;
        }

        if (!Uri.TryCreate(webBaseUrl.Trim().TrimEnd('/'), UriKind.Absolute, out var baseUri) || baseUri.Scheme is not ("http" or "https"))
        {
            return null;
        }

        var value = url.Trim();
        string path;
        if (Uri.TryCreate(value, UriKind.Absolute, out var absolute) && absolute.Scheme is "http" or "https")
        {
            if (!string.Equals(absolute.Host, baseUri.Host, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            path = absolute.AbsolutePath;
        }
        else
        {
            path = value;
        }

        path = path.Trim('/');
        if (path.Length == 0 || path.Contains("..", StringComparison.Ordinal) || !SlugPath().IsMatch(path))
        {
            return null;
        }

        return $"{baseUri.GetLeftPart(UriPartial.Authority)}/{path}";
    }

    [GeneratedRegex(@"^[A-Za-z0-9_\-./]+$", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex SlugPath();
}
