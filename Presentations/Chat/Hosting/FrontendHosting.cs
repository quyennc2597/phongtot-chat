using System.Text.RegularExpressions;
using Microsoft.Extensions.FileProviders;
using Serilog;

namespace Chat.Hosting;

/// <summary>Cấu hình phục vụ giao diện Vue (mã nguồn ở wwwroot/apps) ngay trong app (ADR-0020: một app .NET 8).</summary>
public sealed class FrontendOptions
{
    public const string SectionName = "Frontend";

    /// <summary>Tắt khi muốn tách frontend ra máy chủ tĩnh riêng.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Thư mục build chat-web (tương đối với ContentRoot). Phục vụ ở <c>/</c>.</summary>
    public string ChatWebPath { get; set; } = "wwwroot";

    /// <summary>Thư mục build admin (build với <c>--base-href /admin/</c>). Phục vụ ở <c>/admin/</c>.</summary>
    public string AdminPath { get; set; } = "wwwroot/admin";
}

/// <summary>
/// Một app duy nhất: chat-web ở <c>/</c> (HashLocation nên chỉ cần index.html), admin ở <c>/admin/</c>
/// (path routing → fallback index.html cho đường dẫn không phải file). Không có fallback toàn cục, nên
/// <c>/api/…</c>, <c>/hubs/…</c>, <c>/files/…</c> sai đường dẫn vẫn trả 404 như cũ.
/// </summary>
public static partial class FrontendHosting
{
    public const string AdminRequestPath = "/admin";

    public static WebApplication UseChatFrontend(this WebApplication app)
    {
        var options = app.Configuration.GetSection(FrontendOptions.SectionName).Get<FrontendOptions>() ?? new FrontendOptions();
        if (!options.Enabled)
        {
            return app;
        }

        // D-056: chỉ các site trong Cors:AllowedOrigins được nhúng trang chat bằng iframe (trang cha có thể đưa token qua postMessage).
        var allowedOrigins = app.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        var frameAncestors = FrameAncestors(allowedOrigins);

        var root = app.Environment.ContentRootPath;
        var adminDir = FirstExisting(root, options.AdminPath, "wwwroot/admin");
        var chatDir = FirstExisting(root, options.ChatWebPath, "wwwroot");

        if (adminDir is not null)
        {
            var admin = new PhysicalFileProvider(adminDir);
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = admin, RequestPath = AdminRequestPath });
            var adminStatic = StaticOptions(admin, AdminRequestPath, frameAncestors);
            app.UseStaticFiles(adminStatic);
            // Deep link /admin/inbox/{id} → index.html. ":nonfile" để file thiếu (vd .js cũ) trả 404 thay vì HTML.
            app.MapFallbackToFile($"{AdminRequestPath.TrimStart('/')}/{{*path:nonfile}}", "index.html", StaticOptions(admin, string.Empty, frameAncestors));
        }
        else
        {
            Log.Warning("Chưa có bản build admin ({Path}) → /admin/ không có giao diện. Chạy: cd Presentations/Chat/wwwroot/apps && npm run build:host:dev", Path.GetFullPath(Path.Combine(root, options.AdminPath)));
        }

        if (chatDir is not null)
        {
            var chat = new PhysicalFileProvider(chatDir);
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = chat });
            app.UseStaticFiles(StaticOptions(chat, string.Empty, frameAncestors));
        }
        else
        {
            Log.Warning("Chưa có bản build chat-web ({Path}) → / không có giao diện. Chạy: cd Presentations/Chat/wwwroot/apps && npm run build:host:dev", Path.GetFullPath(Path.Combine(root, options.ChatWebPath)));
        }

        return app;
    }

    private static string? FirstExisting(string contentRoot, params string[] candidates) =>
        candidates
            .Select(c => Path.GetFullPath(Path.Combine(contentRoot, c)))
            .FirstOrDefault(p => File.Exists(Path.Combine(p, "index.html")));

    private static StaticFileOptions StaticOptions(IFileProvider provider, string requestPath, string frameAncestors) => new()
    {
        FileProvider = provider,
        RequestPath = requestPath,
        OnPrepareResponse = ctx =>
        {
            var headers = ctx.Context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            // index.html luôn hỏi lại server (để nhận bản deploy mới); file có hash trong tên cache 1 năm.
            if (ctx.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            {
                headers.CacheControl = "no-cache";
                headers.ContentSecurityPolicy = frameAncestors;
            }
            else if (HashedAsset().IsMatch(ctx.File.Name))
            {
                headers.CacheControl = "public, max-age=31536000, immutable";
            }
        },
    };

    /// <summary>
    /// <c>frame-ancestors 'self' &lt;origin…&gt;</c>: trình duyệt chỉ cho các site này nhúng trang chat bằng iframe (D-056).
    /// Chỉ nhận origin dạng <c>scheme://host[:port]</c> (bỏ giá trị lạ để không chèn được chỉ thị CSP khác).
    /// </summary>
    public static string FrameAncestors(IEnumerable<string> allowedOrigins)
    {
        var origins = allowedOrigins
            .Select(o => o.Trim().TrimEnd('/'))
            .Where(o => Uri.TryCreate(o, UriKind.Absolute, out var u)
                && (string.Equals(u.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) || string.Equals(u.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal))
                && u.GetLeftPart(UriPartial.Authority).Equals(o, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return string.Join(' ', origins.Prepend("frame-ancestors 'self'"));
    }

    /// <summary>Tên file Angular có hash: <c>main-IPDUFQMJ.js</c>, <c>chunk-3XK7QAYV.js</c>, <c>styles-CADW3SUC.css</c>.</summary>
    [GeneratedRegex(@"-[A-Z0-9]{8}\.(js|css)$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 100)]
    private static partial Regex HashedAsset();
}
