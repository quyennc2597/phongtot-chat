using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using PhongTot.Chat.Api.Auth;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Api.Endpoints;

/// <summary>Đăng nhập web (chat-web, admin) bằng tài khoản Phòng Tốt. Bản build cho WebView KHÔNG dùng — native truyền token qua pt-bridge.</summary>
public sealed record LoginRequest(string? UserName, string? Password);

public sealed record LoginResponse(string AccessToken);

/// <summary><c>App</c>: vai trò đã chọn lần trước (customer|broker|host|admin) hoặc null.</summary>
public sealed record SessionTokenResponse(string Token, DateTime ExpiresAt, string? App);

public sealed record ChooseAppRequest(string? App);

/// <summary>
/// Phiên hiện tại: ai đang đăng nhập + các vai trò chat tài khoản được dùng (để web cho chọn khi có nhiều vai trò).
/// <c>Apps</c>: "customer" | "broker" | "host" | "admin" — giá trị gửi lại ở header <c>X-App-Type</c>.
/// </summary>
public sealed record SessionResponse(string UserId, string? UserName, string? DisplayName, IReadOnlyList<string> Apps, DateTime? ExpiresAt);

/// <summary>
/// ADR-0023. Phiên web giữ bằng cookie <c>pt_chat_session</c> (HttpOnly, SameSite=Strict, Secure khi HTTPS, Path=/api/auth):
/// JS không đọc được, chỉ gửi tới /api/auth/* — các API chat khác vẫn xác thực bằng header Bearer như cũ (không mở CSRF).
/// Trang web lấy token vào bộ nhớ qua <c>GET /api/auth/token</c> (kèm header <c>X-PT-Chat</c>) → tải lại trang / chuyển giữa
/// web chat và admin không phải đăng nhập lại. Token hết hạn → cookie vô hiệu → màn đăng nhập.
/// </summary>
public static class AuthEndpoints
{
    public const string SessionCookie = "pt_chat_session";

    /// <summary>Vai trò đã chọn (không phải bí mật — API vẫn kiểm role theo token), giữ để tải lại trang không hỏi lại.</summary>
    public const string AppCookie = "pt_chat_app";
    public const string CsrfHeader = "X-PT-Chat";
    private const string CookiePath = "/api/auth";
    private const int MaxUserName = 100;
    private const int MaxPassword = 200;

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup(CookiePath).WithTags("Auth");

        // Chuyển tiếp tới pfr-api /User/Login (dev: tài khoản seed). Chat không lưu mật khẩu; token chỉ nằm trong cookie HttpOnly.
        auth.MapPost("/login", async (LoginRequest body, HttpContext http, IPhongTotLogin login, WebLoginTokenIssuer issuer, IClock clock, CancellationToken ct) =>
            {
                var userName = body.UserName?.Trim();
                if (string.IsNullOrEmpty(userName) || userName.Length > MaxUserName)
                {
                    return Error.Validation("username_required", "Nhập số điện thoại hoặc tên đăng nhập.").ToProblem();
                }

                if (string.IsNullOrEmpty(body.Password) || body.Password.Length > MaxPassword)
                {
                    return Error.Validation("password_required", "Nhập mật khẩu.").ToProblem();
                }

                var result = await login.LoginAsync(userName, body.Password, ct);
                if (!result.IsSuccess)
                {
                    return result.Error!.ToProblem();
                }

                // Token SSO nhận trực tiếp từ pfr-api → đổi sang token chat (cùng người dùng / role, ký bằng khóa chat).
                var token = issuer.Issue(result.Value!);
                var expires = ExpiryOf(token) ?? clock.UtcNow.AddHours(8);
                http.Response.Cookies.Append(SessionCookie, token, CookieOptions(http, expires));
                http.Response.Cookies.Delete(AppCookie, CookieOptions(http, null));
                return Results.Ok(new LoginResponse(token));
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithName("Login")
            .Produces<LoginResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesErrors();

        // Đổi cookie phiên → token (vào bộ nhớ trang). Bắt buộc header X-PT-Chat (trang khác site không gửi được kèm cookie Strict).
        auth.MapGet("/token", (HttpContext http, IClock clock) =>
            {
                if (!http.Request.Headers.ContainsKey(CsrfHeader))
                {
                    return Error.Forbidden("csrf", "Thiếu header X-PT-Chat.").ToProblem();
                }

                var token = http.Request.Cookies[SessionCookie];
                var expires = string.IsNullOrEmpty(token) ? null : ExpiryOf(token);
                if (expires is null || expires <= clock.UtcNow.AddSeconds(30))
                {
                    if (!string.IsNullOrEmpty(token))
                    {
                        http.Response.Cookies.Delete(SessionCookie, CookieOptions(http, null));
                    }

                    return Results.Problem(title: "Chưa đăng nhập.", statusCode: StatusCodes.Status401Unauthorized, extensions: Code("no_session"));
                }

                http.Response.Headers.CacheControl = "no-store";
                var app = PhongTotApps.Parse(http.Request.Cookies[AppCookie]) is { } a ? AppKey(a) : null;
                return Results.Ok(new SessionTokenResponse(token!, expires.Value, app));
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Api)
            .WithName("GetSessionToken")
            .Produces<SessionTokenResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // Ghi nhớ vai trò người dùng vừa chọn (cùng hạn với cookie phiên).
        auth.MapPost("/app", (ChooseAppRequest body, HttpContext http) =>
            {
                if (!http.Request.Headers.ContainsKey(CsrfHeader))
                {
                    return Error.Forbidden("csrf", "Thiếu header X-PT-Chat.").ToProblem();
                }

                var token = http.Request.Cookies[SessionCookie];
                if (string.IsNullOrEmpty(token) || ExpiryOf(token) is not { } expires)
                {
                    return Results.Problem(title: "Chưa đăng nhập.", statusCode: StatusCodes.Status401Unauthorized, extensions: Code("no_session"));
                }

                if (PhongTotApps.Parse(body.App) is not { } app)
                {
                    return Error.Validation("invalid_app", "Vai trò không hợp lệ.").ToProblem();
                }

                http.Response.Cookies.Append(AppCookie, AppKey(app), CookieOptions(http, expires));
                return Results.NoContent();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Api)
            .WithName("ChooseApp")
            .Produces(StatusCodes.Status204NoContent);

        auth.MapPost("/logout", (HttpContext http) =>
            {
                http.Response.Cookies.Delete(SessionCookie, CookieOptions(http, null));
                http.Response.Cookies.Delete(AppCookie, CookieOptions(http, null));
                return Results.NoContent();
            })
            .AllowAnonymous()
            .WithName("Logout")
            .Produces(StatusCodes.Status204NoContent);

        auth.MapGet("/session", (ClaimsPrincipal user, IOptions<AuthOptions> options) =>
            {
                var userId = user.FindFirst("sub")?.Value ?? user.FindFirst("nameid")?.Value ?? string.Empty;
                var userName = user.FindFirst("unique_name")?.Value;
                var roles = PhongTotApps.ParseRoles(user.FindAll("roles").Concat(user.FindAll("role")).Select(c => c.Value));
                var exp = long.TryParse(user.FindFirst("exp")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var e)
                    ? DateTimeOffset.FromUnixTimeSeconds(e).UtcDateTime
                    : (DateTime?)null;
                return Results.Ok(new SessionResponse(
                    userId,
                    userName,
                    user.FindFirst("name")?.Value ?? user.FindFirst("given_name")?.Value ?? userName,
                    AllowedChatApps(user, roles, options.Value.EffectiveAdminRoles()).Select(AppKey).ToList(),
                    exp));
            })
            .RequireAuthorization(ChatPolicies.ChatUser)
            .RequireRateLimiting(RateLimitPolicies.Api)
            .WithName("GetSession")
            .Produces<SessionResponse>()
            .ProducesErrors();

        return app;
    }

    /// <summary>
    /// Cùng quy tắc với <see cref="ChatIdentityReader"/>: claim <c>app</c> (SSO cấp) → chỉ app đó; ngược lại theo role,
    /// app Admin CHỈ khi có role thuộc <c>Auth:AdminRoles</c> (mặc định Admin, Manager).
    /// </summary>
    public static IReadOnlyList<AppType> AllowedChatApps(ClaimsPrincipal user, IReadOnlyCollection<string> roles, IReadOnlyCollection<string> adminRoles)
    {
        if (PhongTotApps.Parse(user.FindFirst("app")?.Value) is { } fixedApp)
        {
            return [fixedApp];
        }

        var hasAdminRole = roles.Any(r => adminRoles.Contains(r, StringComparer.OrdinalIgnoreCase));
        return PhongTotApps.AllowedApps(roles).Where(a => a != AppType.Admin || hasAdminRole).ToList();
    }

    /// <summary>Hạn của JWT (claim exp) — chỉ đọc, KHÔNG kiểm chữ ký: token dùng ở API chat vẫn qua bước kiểm tra JWT đầy đủ.</summary>
    private static DateTime? ExpiryOf(string token)
    {
        try
        {
            var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);
            return jwt.ValidTo == DateTime.MinValue ? null : jwt.ValidTo;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static CookieOptions CookieOptions(HttpContext http, DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = http.Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = CookiePath,
        IsEssential = true,
        Expires = expires is { } e ? new DateTimeOffset(DateTime.SpecifyKind(e, DateTimeKind.Utc)) : null,
    };

    private static Dictionary<string, object?> Code(string code) => new(StringComparer.Ordinal) { ["code"] = code };

    private static string AppKey(AppType app) => app switch
    {
        AppType.Broker => "broker",
        AppType.Host => "host",
        AppType.Admin => "admin",
        _ => "customer",
    };
}
