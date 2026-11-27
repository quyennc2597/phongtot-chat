using System.Threading.RateLimiting;
using PhongTot.Chat.Api.Realtime;

namespace PhongTot.Chat.Api.Endpoints;

/// <summary>Rate limit theo người dùng (claim sub/nameid), không đăng nhập thì theo IP.</summary>
public static class RateLimitPolicies
{
    public const string Api = "api";

    /// <summary>20 tin / 10 giây / người (PROMPT mục 9). Hub có bộ đếm riêng cùng ngưỡng.</summary>
    public const string Send = "send";

    public const string Upload = "upload";

    /// <summary>GET /files (ẩn danh, chữ ký HMAC) — theo IP thật (sau UseForwardedHeaders).</summary>
    public const string Files = "files";

    /// <summary>POST /api/auth/login (ẩn danh) — 10 lần / 5 phút / IP, chống dò mật khẩu.</summary>
    public const string Login = "login";

    public static IServiceCollection AddChatRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(Api, ctx => RateLimitPartition.GetFixedWindowLimiter(
                PartitionKey(ctx),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.AddPolicy(Send, ctx => RateLimitPartition.GetSlidingWindowLimiter(
                PartitionKey(ctx),
                _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = HubSendRateLimiter.PermitLimit,
                    Window = HubSendRateLimiter.Window,
                    SegmentsPerWindow = 5,
                    QueueLimit = 0,
                }));
            o.AddPolicy(Upload, ctx => RateLimitPartition.GetFixedWindowLimiter(
                PartitionKey(ctx),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.AddPolicy(Files, ctx => RateLimitPartition.GetFixedWindowLimiter(
                "ip:" + (ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 600, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.AddPolicy(Login, ctx => RateLimitPartition.GetFixedWindowLimiter(
                "login-ip:" + (ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));
            o.OnRejected = async (ctx, ct) =>
            {
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                {
                    ctx.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retry.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                await TypedResults.Problem(
                        title: "Bạn thao tác quá nhanh, vui lòng thử lại sau.",
                        statusCode: StatusCodes.Status429TooManyRequests,
                        extensions: new Dictionary<string, object?>(StringComparer.Ordinal) { ["code"] = "rate_limited" })
                    .ExecuteAsync(ctx.HttpContext);
            };
        });
        return services;
    }

    private static string PartitionKey(HttpContext ctx) =>
        ctx.User.FindFirst("sub")?.Value
        ?? ctx.User.FindFirst("nameid")?.Value
        ?? "ip:" + (ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown");
}
