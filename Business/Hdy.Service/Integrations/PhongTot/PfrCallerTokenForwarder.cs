using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;

namespace Hdy.Service.Integrations.PhongTot;

/// <summary>
/// Không cấu hình <c>PhongTot:ServiceToken</c> → gọi pfr-api bằng CHÍNH token pfr-api của người đang dùng chat
/// (header <c>Authorization: Bearer</c>, hoặc <c>access_token</c> của kết nối Hub). Vd. khách mở chat với
/// <c>targetUserName</c> → <c>/User/GetProfile?userName=</c> chỉ cần một token hợp lệ là lấy được hồ sơ môi giới.
/// Chỉ gắn vào HttpClient của pfr-api (đúng hệ thống đã cấp token). Không có request (job nền) → gọi không token.
/// </summary>
public sealed class PfrCallerTokenForwarder(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Headers.Authorization is null && CallerToken(accessor.HttpContext) is { } token)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return base.SendAsync(request, cancellationToken);
    }

    private static string? CallerToken(HttpContext? ctx)
    {
        if (ctx is null)
        {
            return null;
        }

        var header = ctx.Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var value = header["Bearer ".Length..].Trim();
            return value.Length > 0 ? value : null;
        }

        // Hub (WebSocket / SSE) không gửi được header → token ở query (AuthSetup chỉ nhận ở đường dẫn Hub).
        var query = ctx.Request.Query["access_token"].FirstOrDefault();
        return string.IsNullOrWhiteSpace(query) ? null : query;
    }
}
