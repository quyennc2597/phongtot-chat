using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Hdy.Service.Integrations.PhongTot;

/// <summary>Cấu hình "PhongTot" — tích hợp pfr-api. ServiceToken đọc từ biến môi trường <c>PhongTot__ServiceToken</c>.</summary>
public sealed class PhongTotOptions
{
    public const string SectionName = "PhongTot";

    public string ApiBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gốc pfr-api dùng cho ĐĂNG NHẬP WEB (<c>POST /User/Login</c>, vd. https://pfr.phongtot.com). Rỗng → dùng <see cref="ApiBaseUrl"/>
    /// (khi không dùng dữ liệu giả). Đặt được cả khi <see cref="UseFake"/> = true: đăng nhập tài khoản Phòng Tốt thật trên môi trường dev.
    /// </summary>
    public string LoginBaseUrl { get; set; } = string.Empty;

    /// <summary>Token máy-với-máy gửi kèm header Authorization: Bearer.</summary>
    public string ServiceToken { get; set; } = string.Empty;

    /// <summary>true → dùng Fake* với dữ liệu seed (dev, không cần pfr-api).</summary>
    public bool UseFake { get; set; }

    /// <summary>
    /// Chỉ có tác dụng khi <see cref="UseFake"/> = true: vẫn dùng người dùng giả (dev token) nhưng lấy phòng / tòa nhà
    /// THẬT từ pfr-api (<see cref="ApiBaseUrl"/>). Dùng để xem thông tin phòng pfr trên chat khi dev.
    /// </summary>
    public bool UseRealRoomCatalog { get; set; }

    /// <summary>Gốc URL ảnh khi pfr-api trả đường dẫn tương đối và không có ServerPath (vd. https://img.phongtot.com).</summary>
    public string MediaBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gốc trang web phongtot.com để dựng link trang tòa nhà từ <c>Url</c> (slug tương đối) của pfr-api
    /// (vd. "cho-thue-phong-tro-hn/quan-cau-giay/timehouse-...-tn4415" → https://phongtot.com/cho-thue-...). Rỗng → không dựng link.
    /// </summary>
    public string WebBaseUrl { get; set; } = "https://phongtot.com";

    /// <summary>
    /// Tên miền trang web Phòng Tốt mà tin "Khách đang xem: &lt;link&gt;" được nhận (link do trang phongtot.com gửi qua <c>?page=</c>).
    /// Link khác tên miền bị bỏ. Dev thêm "localhost" (appsettings.Development.json).
    /// </summary>
    public string[] PageHosts { get; set; } = ["phongtot.com", "www.phongtot.com"];

    /// <summary>
    /// true → push tin nhắn / thông báo hàng loạt qua pfr-api (<see cref="PushPath"/>): pfr giữ token FCM của từng app
    /// (PFR/PFP/PFH) và gửi bằng project Firebase của app đó. false → chat tự gửi FCM (mục "Firebase").
    /// </summary>
    public bool UsePfrPush { get; set; }

    /// <summary>Đường dẫn endpoint nội bộ của pfr-api nhận yêu cầu push.</summary>
    public string PushPath { get; set; } = "/api/internal/chat-push";

    /// <summary>
    /// Endpoint nội bộ của pfr-api trả UserName chủ nhà theo roomId (<c>{ hostUserName }</c>), cần <see cref="InternalKey"/>.
    /// Dùng khi phòng không có môi giới → mở chat với chủ nhà. Bỏ trống <see cref="InternalKey"/> → không gọi.
    /// </summary>
    public string RoomContactPath { get; set; } = "/api/internal/chat-room-contact";

    /// <summary>
    /// D-060: endpoint nội bộ của pfr-api trả hồ sơ + Roles theo UserName (<c>?userName=</c>), cần <see cref="InternalKey"/>.
    /// Dùng khi tra người nhận chưa có trong DB chat (vd. chủ nhà / quản lý tòa nhà), không phụ thuộc token người đang chat.
    /// </summary>
    public string UserProfilePath { get; set; } = "/api/internal/chat-user-profile";

    /// <summary>
    /// Khóa máy-với-máy gửi trong header <c>X-Internal-Key</c> khi gọi <see cref="PushPath"/>, <see cref="RoomContactPath"/>, <see cref="UserProfilePath"/>
    /// (≥ 32 ký tự, trùng <c>ChatPush:InternalKey</c> của pfr-api). Push có thể dùng <see cref="ServiceToken"/> thay thế.
    /// Đặt trong appsettings.Production.json trên server, không commit.
    /// </summary>
    public string InternalKey { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 10;

    public int CacheMinutes { get; set; } = 5;
}

/// <summary>
/// Typed HttpClient gọi pfr-api (route MVC <c>/{controller}/{action}</c>). Resilience (timeout, retry, circuit breaker)
/// cấu hình ở DI. Response <c>ReturnResult { IsSuccess, Message, Data }</c> được parse lỏng bằng JsonElement,
/// không phân biệt hoa thường. Lỗi / timeout → null (chat đã có snapshot trong DB).
/// </summary>
public sealed partial class PfrApiClient(HttpClient http, ILogger<PfrApiClient> logger)
{
    /// <summary>GET và trả phần <c>Data</c> (hoặc cả body nếu không phải ReturnResult, vd. mảng của Autocomplete).</summary>
    /// <param name="internalKey">Có → gửi header <c>X-Internal-Key</c> (endpoint nội bộ); chỉ gửi qua https hoặc localhost.</param>
    public async Task<JsonElement?> GetDataAsync(string pathAndQuery, CancellationToken ct, string? internalKey = null)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, pathAndQuery);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (!string.IsNullOrWhiteSpace(internalKey))
            {
                if (http.BaseAddress is not { } baseUri
                    || (!string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) && !baseUri.IsLoopback))
                {
                    LogKeyRefused(logger, Route(pathAndQuery));
                    return null;
                }

                request.Headers.Add(PfrPushSender.KeyHeader, internalKey.Trim());
            }

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                LogHttpFailed(logger, Route(pathAndQuery), (int)response.StatusCode);
                return null;
            }

            await using var body = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(body, cancellationToken: ct);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && PfrJson.TryGet(root, "IsSuccess", out var ok))
            {
                if (ok.ValueKind != JsonValueKind.True)
                {
                    return null;
                }

                return PfrJson.TryGet(root, "Data", out var data) ? data.Clone() : null;
            }

            return root.Clone();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or Polly.Timeout.TimeoutRejectedException or Polly.CircuitBreaker.BrokenCircuitException)
        {
            if (ct.IsCancellationRequested)
            {
                throw;
            }

            LogException(logger, ex, Route(pathAndQuery));
            return null;
        }
    }

    /// <summary>Chỉ log phần đường dẫn (không log query có thể chứa từ khóa tìm kiếm / username).</summary>
    private static string Route(string pathAndQuery)
    {
        var q = pathAndQuery.IndexOf('?', StringComparison.Ordinal);
        return q < 0 ? pathAndQuery : pathAndQuery[..q];
    }

    [LoggerMessage(EventId = 7001, Level = LogLevel.Warning, Message = "pfr-api {Route} trả HTTP {Status}")]
    private static partial void LogHttpFailed(ILogger logger, string route, int status);

    [LoggerMessage(EventId = 7002, Level = LogLevel.Warning, Message = "pfr-api {Route} lỗi")]
    private static partial void LogException(ILogger logger, Exception ex, string route);

    [LoggerMessage(EventId = 7003, Level = LogLevel.Warning, Message = "Không gửi khóa nội bộ tới pfr-api {Route}: ApiBaseUrl không phải https")]
    private static partial void LogKeyRefused(ILogger logger, string route);
}

/// <summary>Đọc JSON lỏng: tên thuộc tính không phân biệt hoa thường, số có thể là chuỗi.</summary>
public static class PfrJson
{
    public static bool TryGet(JsonElement obj, string name, out JsonElement value)
    {
        value = default;
        if (obj.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var p in obj.EnumerateObject())
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
            {
                value = p.Value;
                return true;
            }
        }

        return false;
    }

    public static string? GetString(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGet(obj, name, out var v))
            {
                continue;
            }

            var s = v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.GetRawText(),
                _ => null,
            };
            if (!string.IsNullOrWhiteSpace(s))
            {
                return s.Trim();
            }
        }

        return null;
    }

    public static decimal? GetDecimal(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGet(obj, name, out var v))
            {
                continue;
            }

            if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d))
            {
                return d;
            }

            if (v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out d))
            {
                return d;
            }
        }

        return null;
    }

    public static int? GetInt(JsonElement obj, params string[] names)
    {
        var d = GetDecimal(obj, names);
        return d is null ? null : (int)d.Value;
    }

    public static IReadOnlyList<string> GetStringArray(JsonElement obj, string name)
    {
        if (!TryGet(obj, name, out var v))
        {
            return [];
        }

        if (v.ValueKind == JsonValueKind.Array)
        {
            return v.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToList();
        }

        return v.ValueKind == JsonValueKind.String ? [v.GetString()!] : [];
    }

    public static JsonElement? GetObject(JsonElement obj, string name) =>
        TryGet(obj, name, out var v) && v.ValueKind == JsonValueKind.Object ? v : null;
}
