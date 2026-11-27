using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Integrations.PhongTot;

/// <summary>
/// Đăng nhập qua pfr-api <c>POST /User/Login</c> (đúng API app Phòng Tốt đang dùng; pfr-api chuyển tiếp sang SSO).
/// Body <c>{ userName, password }</c> — KHÔNG gửi <c>Firebase</c> nên pfr-api không đăng ký thiết bị.
/// Response <c>TokenMessage { IsSuccess, Message, Token }</c>; HTTP 400 khi sai tài khoản / mật khẩu / tài khoản bị khóa.
/// Không retry (tránh đăng nhập lặp), không ghi log mật khẩu / token.
/// </summary>
public sealed partial class PfrLoginClient(HttpClient http, ILogger<PfrLoginClient> logger) : IPhongTotLogin
{
    private const int MaxMessageLength = 200;

    public async Task<Result<string>> LoginAsync(string userName, string password, CancellationToken ct)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("User/Login", new { userName, password }, ct);
            JsonElement root = default;
            var hasBody = false;
            if (response.Content.Headers.ContentType?.MediaType?.Contains("json", StringComparison.OrdinalIgnoreCase) == true)
            {
                await using var body = await response.Content.ReadAsStreamAsync(ct);
                using var doc = await JsonDocument.ParseAsync(body, cancellationToken: ct);
                root = doc.RootElement.Clone();
                hasBody = true;
            }

            var message = hasBody && PfrJson.TryGet(root, "Message", out var m) && m.ValueKind == JsonValueKind.String ? Trim(m.GetString()) : null;
            var ok = hasBody && PfrJson.TryGet(root, "IsSuccess", out var s) && s.ValueKind == JsonValueKind.True;
            var token = hasBody && PfrJson.TryGet(root, "Token", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;

            if (response.IsSuccessStatusCode && ok && !string.IsNullOrWhiteSpace(token))
            {
                return token;
            }

            // 400 = pfr-api / SSO từ chối (sai mật khẩu, không có tài khoản, bị khóa) → đưa nguyên thông báo của Phòng Tốt.
            if ((int)response.StatusCode is >= 400 and < 500)
            {
                return Error.Validation("invalid_credentials", message ?? "Tài khoản hoặc mật khẩu không đúng.");
            }

            LogLoginFailed(logger, (int)response.StatusCode);
            return Error.Unavailable("login_unavailable", "Hệ thống đăng nhập Phòng Tốt đang bận. Vui lòng thử lại sau.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogLoginError(logger, ex);
            return Error.Unavailable("login_unavailable", "Không kết nối được hệ thống đăng nhập Phòng Tốt. Vui lòng thử lại sau.");
        }
    }

    private static string? Trim(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var t = text.Trim();
        return t.Length > MaxMessageLength ? t[..MaxMessageLength] : t;
    }

    [LoggerMessage(EventId = 7010, Level = LogLevel.Warning, Message = "pfr-api /User/Login trả HTTP {Status}")]
    private static partial void LogLoginFailed(ILogger logger, int status);

    [LoggerMessage(EventId = 7011, Level = LogLevel.Warning, Message = "pfr-api /User/Login lỗi kết nối")]
    private static partial void LogLoginError(ILogger logger, Exception ex);
}
