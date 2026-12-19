using System.Net.Http.Json;
using System.Text.Json;
using Hdy.Service.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hdy.Service.Integrations.PhongTot;

/// <summary>
/// Nhờ pfr-api gửi push Firebase: <c>POST {PushPath}</c> với header <c>X-Internal-Key</c> và/hoặc <c>Authorization: Bearer {ServiceToken}</c>.
/// Body: <c>{ appType: "PFR"|"PFP"|"PFH", userNames, title, body, data, badge }</c> (<c>badge</c>: số chưa đọc 0–99, null = không đổi). pfr-api tra token trong UserDevice theo
/// UserName + AppType và đưa vào hàng đợi thông báo sẵn có (NotificationService → RabbitMQ → FirebasePushService của app đó).
/// Lỗi HTTP / timeout → ném lỗi (PushDispatcher quyết định có cho Hangfire thử lại hay không).
/// </summary>
public sealed partial class PfrPushSender(HttpClient http, IOptions<PhongTotOptions> options, ILogger<PfrPushSender> logger) : IUserPushSender
{
    public const string KeyHeader = "X-Internal-Key";

    /// <summary>Mã app bên pfr-api (AppTypes của pfr). Admin không có app di động → null.</summary>
    public static string? ToPfrAppType(AppType appType) => appType switch
    {
        AppType.Customer => "PFR",
        AppType.Broker => "PFP",
        AppType.Host => "PFH",
        _ => null,
    };

    public async Task<int> SendAsync(AppType appType, IReadOnlyCollection<string> userNames, PushMessage message, CancellationToken ct)
    {
        var pfrApp = ToPfrAppType(appType);
        if (pfrApp is null || userNames.Count == 0)
        {
            return 0;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, options.Value.PushPath)
        {
            Content = JsonContent.Create(new
            {
                appType = pfrApp,
                userNames,
                title = message.Title,
                body = message.Body,
                data = message.Data,
                badge = message.Badge,
            }),
        };
        // pfr-api chọn một trong hai: khóa nội bộ, hoặc JWT tài khoản dịch vụ (ServiceToken) có quyền gửi.
        if (!string.IsNullOrWhiteSpace(options.Value.InternalKey))
        {
            request.Headers.Add(KeyHeader, options.Value.InternalKey);
        }

        if (!string.IsNullOrWhiteSpace(options.Value.ServiceToken))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", options.Value.ServiceToken);
        }

        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            // Không ghi body (có thể chứa dữ liệu người dùng), chỉ mã lỗi.
            throw new HttpRequestException($"pfr-api trả {(int)response.StatusCode} khi gửi push.", null, response.StatusCode);
        }

        var sent = await ReadSentAsync(response, ct);
        LogSent(logger, pfrApp, userNames.Count, sent);
        return sent;
    }

    /// <summary>Đọc lỏng số thiết bị đã gửi: <c>{ sent }</c> hoặc ReturnResult <c>{ isSuccess, data: { sent } }</c>.</summary>
    private static async Task<int> ReadSentAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return 0;
            }

            if (TryGet(root, "isSuccess", out var ok) && ok.ValueKind == JsonValueKind.False)
            {
                throw new HttpRequestException("pfr-api báo gửi push không thành công.");
            }

            var holder = TryGet(root, "data", out var data) && data.ValueKind == JsonValueKind.Object ? data : root;
            return TryGet(holder, "sent", out var sent) && sent.TryGetInt32(out var n) ? n : 0;
        }
        catch (JsonException)
        {
            return 0;
        }
    }

    private static bool TryGet(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var p in obj.EnumerateObject())
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    [LoggerMessage(EventId = 6101, Level = LogLevel.Debug, Message = "pfr-api push {AppType}: {Users} người, {Sent} thiết bị")]
    private static partial void LogSent(ILogger logger, string appType, int users, int sent);
}
