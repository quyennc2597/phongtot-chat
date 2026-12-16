using System.Globalization;
using System.Security.Claims;
using Chat.Auth;
using Hdy.Common.Enums;
using Hdy.Service.Abstractions;
using Hdy.Service.Common;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Chat.Endpoints;

/// <summary>Đăng nhập web (chat-web, admin) bằng tài khoản Phòng Tốt. Bản build cho WebView KHÔNG dùng — native truyền token qua pt-bridge.</summary>
public sealed record LoginRequest(string? UserName, string? Password);

public sealed record LoginResponse(string AccessToken);

/// <summary>Khách chưa có tài khoản: số điện thoại (bắt buộc) + tên (không bắt buộc) — ADR-0027.</summary>
/// <summary>
/// Khách chưa đăng nhập (ADR-0027). <c>UserName</c> (D-057): UserName khách do trang tích hợp gửi kèm — chưa kiểm chứng, chỉ ghép
/// vào tên hiển thị "Tên (UserName)", không phải danh tính.
/// </summary>
public sealed record GuestLoginRequest(string? Phone, string? Name, string? UserName = null);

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

    /// <summary>
    /// Khung chat KHÁCH (nút chat ở phongtot.com, <c>?app=customer</c>) gửi header <c>X-PT-Chat-Scope: customer</c> → dùng cặp cookie phiên RIÊNG.
    /// Nhân viên đăng nhập admin / môi giới trên cùng trình duyệt không bị dùng làm "khách", và khách nhập SĐT không đá văng phiên admin.
    /// </summary>
    public const string ScopeHeader = "X-PT-Chat-Scope";
    public const string CustomerSessionCookie = "pt_chat_customer_session";
    public const string CustomerAppCookie = "pt_chat_customer_app";

    private static bool IsCustomerScope(HttpContext http) =>
        string.Equals(http.Request.Headers[ScopeHeader].ToString(), "customer", StringComparison.Ordinal);

    private static string SessionCookieOf(HttpContext http) => IsCustomerScope(http) ? CustomerSessionCookie : SessionCookie;

    private static string AppCookieOf(HttpContext http) => IsCustomerScope(http) ? CustomerAppCookie : AppCookie;

    /// <summary>"Ghi nhớ khách" (chat chỉ cần SĐT): giữ sau khi thoát, chỉ dùng ở <c>POST /api/auth/guest</c> — xem <see cref="WebLoginTokenIssuer.RecallGuest"/>.</summary>
    public const string GuestCookie = "pt_chat_guest";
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
                http.Response.Cookies.Append(SessionCookieOf(http), token, CookieOptions(http, expires));
                http.Response.Cookies.Delete(AppCookieOf(http), CookieOptions(http, null));
                return ApiResults.Ok(new LoginResponse(token));
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithName("Login")
            .Produces<ResponseDto<LoginResponse>>()
            .Produces<ResponseDto<object>>(StatusCodes.Status401Unauthorized)
            .Produces<ResponseDto<object>>(StatusCodes.Status503ServiceUnavailable)
            .ProducesErrors();

        // ADR-0027: khách chỉ nhập số điện thoại là chat được. Danh tính khách MỚI (guest-…), KHÔNG phải tài khoản Phòng Tốt
        // của số đó → nhập số người khác không đọc được tin của họ. Phiên gắn trình duyệt qua cùng cookie pt_chat_session.
        auth.MapPost("/guest", (GuestLoginRequest body, HttpContext http, IOptions<GuestChatOptions> guest, WebLoginTokenIssuer issuer, IClock clock) =>
            {
                if (!guest.Value.Enabled)
                {
                    return Error.Forbidden("guest_disabled", "Chưa hỗ trợ chat không cần tài khoản. Vui lòng đăng nhập.").ToProblem();
                }

                if (GuestIdentity.NormalizePhone(body.Phone) is not { } phone)
                {
                    return Error.Validation("invalid_phone", "Số điện thoại không hợp lệ. Ví dụ: 0912 345 678.").ToProblem();
                }

                var displayName = GuestIdentity.DisplayName(phone, GuestIdentity.CleanName(body.Name), GuestIdentity.CleanUserName(body.UserName));
                var lifetime = guest.Value.SessionLifetime();
                // Cùng trình duyệt + đúng số đã nhập lần trước → dùng lại khách cũ (hội thoại cũ); khác → khách mới (ADR-0027, bổ sung).
                var remember = guest.Value.RememberLifetime();
                var userId = (remember is null ? null : issuer.RecallGuest(http.Request.Cookies[GuestCookie], phone)) ?? GuestIdentity.NewUserId();
                var token = issuer.IssueGuest(userId, phone, displayName, lifetime);
                if (token is null)
                {
                    return Error.Forbidden("guest_disabled", "Chưa hỗ trợ chat không cần tài khoản. Vui lòng đăng nhập.").ToProblem();
                }

                http.Response.Cookies.Append(SessionCookieOf(http), token, CookieOptions(http, clock.UtcNow + lifetime));
                http.Response.Cookies.Append(AppCookieOf(http), "customer", CookieOptions(http, clock.UtcNow + lifetime));
                if (remember is { } keep && issuer.RememberGuest(userId, phone, clock.UtcNow + keep) is { } remembered)
                {
                    http.Response.Cookies.Append(GuestCookie, remembered, CookieOptions(http, clock.UtcNow + keep));
                }

                return ApiResults.Ok(new LoginResponse(token));
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithName("GuestLogin")
            .Produces<ResponseDto<LoginResponse>>()
            .ProducesErrors();

        // Đổi cookie phiên → token (vào bộ nhớ trang). Bắt buộc header X-PT-Chat (trang khác site không gửi được kèm cookie Strict).
        auth.MapGet("/token", (HttpContext http, IClock clock) =>
            {
                if (!http.Request.Headers.ContainsKey(CsrfHeader))
                {
                    return Error.Forbidden("csrf", "Thiếu header X-PT-Chat.").ToProblem();
                }

                var token = http.Request.Cookies[SessionCookieOf(http)];
                var expires = string.IsNullOrEmpty(token) ? null : ExpiryOf(token);
                if (expires is null || expires <= clock.UtcNow.AddSeconds(30))
                {
                    if (!string.IsNullOrEmpty(token))
                    {
                        http.Response.Cookies.Delete(SessionCookieOf(http), CookieOptions(http, null));
                    }

                    return ApiResults.Fail(StatusCodes.Status401Unauthorized, "no_session", "Chưa đăng nhập.");
                }

                http.Response.Headers.CacheControl = "no-store";
                var app = PhongTotApps.Parse(http.Request.Cookies[AppCookieOf(http)]) is { } a ? AppKey(a) : null;
                return ApiResults.Ok(new SessionTokenResponse(token!, expires.Value, app));
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Api)
            .WithName("GetSessionToken")
            .Produces<ResponseDto<SessionTokenResponse>>()
            .Produces<ResponseDto<object>>(StatusCodes.Status401Unauthorized);

        // Ghi nhớ vai trò người dùng vừa chọn (cùng hạn với cookie phiên).
        auth.MapPost("/app", (ChooseAppRequest body, HttpContext http) =>
            {
                if (!http.Request.Headers.ContainsKey(CsrfHeader))
                {
                    return Error.Forbidden("csrf", "Thiếu header X-PT-Chat.").ToProblem();
                }

                var token = http.Request.Cookies[SessionCookieOf(http)];
                if (string.IsNullOrEmpty(token) || ExpiryOf(token) is not { } expires)
                {
                    return ApiResults.Fail(StatusCodes.Status401Unauthorized, "no_session", "Chưa đăng nhập.");
                }

                if (PhongTotApps.Parse(body.App) is not { } app)
                {
                    return Error.Validation("invalid_app", "Vai trò không hợp lệ.").ToProblem();
                }

                http.Response.Cookies.Append(AppCookieOf(http), AppKey(app), CookieOptions(http, expires));
                return ApiResults.Done();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Api)
            .WithName("ChooseApp")
            .Produces<ResponseDto<object>>();

        auth.MapPost("/logout", (HttpContext http) =>
            {
                // Cookie khách là SameSite=None (D-049) → trang khác site không được tự gửi form đăng xuất.
                if (!http.Request.Headers.ContainsKey(CsrfHeader))
                {
                    return Error.Forbidden("csrf", "Thiếu header X-PT-Chat.").ToProblem();
                }

                http.Response.Cookies.Delete(SessionCookieOf(http), CookieOptions(http, null));
                http.Response.Cookies.Delete(AppCookieOf(http), CookieOptions(http, null));
                return ApiResults.Done();
            })
            .AllowAnonymous()
            .WithName("Logout")
            .Produces<ResponseDto<object>>();

        auth.MapGet("/session", (ClaimsPrincipal user, IOptions<AuthOptions> options) =>
            {
                var userId = user.FindFirst("sub")?.Value ?? user.FindFirst("nameid")?.Value ?? string.Empty;
                var userName = user.FindFirst("unique_name")?.Value;
                var roles = PhongTotApps.ParseRoles(user.FindAll("roles").Concat(user.FindAll("role")).Select(c => c.Value));
                var exp = long.TryParse(user.FindFirst("exp")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var e)
                    ? DateTimeOffset.FromUnixTimeSeconds(e).UtcDateTime
                    : (DateTime?)null;
                return ApiResults.Ok(new SessionResponse(
                    userId,
                    userName,
                    user.FindFirst("name")?.Value ?? user.FindFirst("given_name")?.Value ?? userName,
                    AllowedChatApps(user, roles, options.Value.EffectiveAdminRoles()).Select(AppKey).ToList(),
                    exp));
            })
            .RequireAuthorization(ChatPolicies.ChatUser)
            .RequireRateLimiting(RateLimitPolicies.Api)
            .WithName("GetSession")
            .Produces<ResponseDto<SessionResponse>>()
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

    /// <summary>
    /// D-049: chat chạy ở tên miền KHÁC site web (chat.phongtot.com nhúng trong phongtot.com; trước là chat.homedy.com) → cookie phiên KHÁCH
    /// (<c>X-PT-Chat-Scope: customer</c>, khung nhúng) dùng <c>SameSite=None; Secure; Partitioned</c> (CHIPS): trình duyệt
    /// giữ cookie riêng cho khung chat nằm trong phongtot.com, site khác không dùng được. Chỉ khi HTTPS (None bắt buộc Secure).
    /// Cookie nhân viên (admin / môi giới mở thẳng trang chat) giữ <c>SameSite=Strict</c>.
    /// </summary>
    private static CookieOptions CookieOptions(HttpContext http, DateTime? expires)
    {
        var embedded = http.Request.IsHttps && IsCustomerScope(http);
        var options = new CookieOptions
        {
            HttpOnly = true,
            Secure = http.Request.IsHttps,
            SameSite = embedded ? SameSiteMode.None : SameSiteMode.Strict,
            Path = CookiePath,
            IsEssential = true,
            Expires = expires is { } e ? new DateTimeOffset(DateTime.SpecifyKind(e, DateTimeKind.Utc)) : null,
        };
        if (embedded)
        {
            options.Extensions.Add("Partitioned");
        }

        return options;
    }


    private static string AppKey(AppType app) => app == AppType.Admin ? "admin" : RoleProfiles.Find(app)?.Key ?? "customer";
}
