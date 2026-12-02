using System.Globalization;
using System.Security.Claims;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Api.Auth;

/// <summary>Danh tính đọc từ JWT pfr-api + app client chọn (đã kiểm tra role).</summary>
public sealed record ChatIdentity(
    string UserId,
    string? UserName,
    string? DisplayName,
    string? AvatarUrl,
    string? Phone,
    AppType AppTypeId,
    IReadOnlyCollection<string> Roles,
    long? ExpiresAtUnix);

/// <summary>
/// Ánh xạ claim pfr-api (MapInboundClaims = false nên tên claim giữ nguyên):
/// UserId = sub ?? nameid · UserName = unique_name · tên = name ?? given_name ?? unique_name · avatar ·
/// phone_number ?? mobile · roles (chuỗi JSON array) + role.
/// AppTypeId: claim <c>app</c> (SSO cấp, tin cậy) → header <c>X-App-Type</c> / query <c>app</c> (client chọn, PHẢI có role tương ứng)
/// → suy từ role như pfr-api <c>AppTypes.FromRoles</c>.
/// </summary>
public static class ChatIdentityReader
{
    public const string AppHeader = "X-App-Type";
    public const string AppQuery = "app";

    /// <summary>Quyết định #28: chỉ các role này được dùng app Admin của chat (cấu hình <c>Auth:AdminRoles</c>).</summary>
    public static readonly IReadOnlyCollection<string> DefaultAdminRoles = ["Admin", "Manager"];

    public static Result<ChatIdentity> Read(ClaimsPrincipal user, HttpContext? http) => Read(user, http, DefaultAdminRoles);

    public static Result<ChatIdentity> Read(ClaimsPrincipal user, HttpContext? http, IReadOnlyCollection<string> adminRoles)
    {
        if (user.Identity?.IsAuthenticated != true)
        {
            return Error.Forbidden("unauthenticated", "Chưa đăng nhập.");
        }

        var userId = First(user, "sub", "nameid", ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId) || userId.Length > 64)
        {
            return Error.Forbidden("invalid_identity", "Token thiếu định danh người dùng.");
        }

        var roles = PhongTotApps.ParseRoles(user.FindAll("roles").Concat(user.FindAll("role")).Select(c => c.Value));
        var app = ResolveApp(user, http, roles, adminRoles);
        if (!app.IsSuccess)
        {
            return app.Error!;
        }

        long? exp = long.TryParse(First(user, "exp"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var e) ? e : null;
        var userName = First(user, "unique_name");
        return new ChatIdentity(
            userId.Trim(),
            userName,
            First(user, "name", "given_name") ?? userName,
            First(user, "avatar", "picture"),
            First(user, "phone_number", "mobile"),
            app.Value,
            roles,
            exp);
    }

    private static Result<AppType> ResolveApp(ClaimsPrincipal user, HttpContext? http, IReadOnlyCollection<string> roles, IReadOnlyCollection<string> adminRoles)
    {
        var claimApp = First(user, "app");
        if (claimApp is not null)
        {
            return PhongTotApps.Parse(claimApp) is { } fromClaim
                ? fromClaim
                : Error.Forbidden("invalid_app", "Claim app không hợp lệ.");
        }

        string? requested = null;
        if (http is not null)
        {
            requested = http.Request.Headers[AppHeader].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(requested))
            {
                requested = http.Request.Query[AppQuery].FirstOrDefault();
            }
        }

        var hasAdminRole = roles.Any(r => adminRoles.Contains(r, StringComparer.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(requested))
        {
            // Suy như pfr-api; role Work không thuộc Auth:AdminRoles (Salesman, Digman…) → dùng như khách thuê.
            var inferred = PhongTotApps.FromRoles(roles);
            return inferred == AppType.Admin && !hasAdminRole ? AppType.Customer : inferred;
        }

        if (PhongTotApps.Parse(requested) is not { } app)
        {
            return Error.Validation("invalid_app", "X-App-Type phải là PFR|PFP|PFH|PFW hoặc customer|broker|host|admin.");
        }

        if (app == AppType.Admin && !hasAdminRole)
        {
            return Error.Forbidden("app_not_allowed", "Tài khoản không có quyền quản trị chat.");
        }

        return PhongTotApps.IsAllowed(app, roles)
            ? app
            : Error.Forbidden("app_not_allowed", "Tài khoản không có quyền dùng ứng dụng này.");
    }

    private static string? First(ClaimsPrincipal user, params string[] types)
    {
        foreach (var type in types)
        {
            var value = user.FindFirst(type)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }
}
