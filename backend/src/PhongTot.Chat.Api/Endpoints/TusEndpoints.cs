using System.Globalization;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PhongTot.Chat.Api.Auth;
using PhongTot.Chat.Api.Options;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Files;
using tusdotnet;
using tusdotnet.Interfaces;
using tusdotnet.Models;
using tusdotnet.Models.Configuration;
using tusdotnet.Models.Expiration;
using tusdotnet.Stores;
using FileOptions = PhongTot.Chat.Service.Files.FileOptions;

namespace PhongTot.Chat.Api.Endpoints;

/// <summary>
/// Upload video lớn bằng tus (tải từng phần, tải tiếp khi mất mạng) tại <c>/api/files/tus</c>.
/// Metadata bắt buộc: <c>conversationId</c>; tuỳ chọn: <c>filename</c>, <c>width</c>, <c>height</c>, <c>durationSec</c>.
/// Khi xong, file tạm được chuyển qua <see cref="IFileService.UploadAsync"/> (kiểm tra magic bytes, quyền, kích thước) rồi xoá;
/// client lấy kết quả (attachmentId, key) tại <c>GET /api/files/tus-result/{fileId}</c>.
/// Khuyến nghị client gửi từng phần ≤ 5MB.
/// </summary>
public static class TusEndpoints
{
    public const string TusPath = "/api/files/tus";
    private static readonly TimeSpan _resultTtl = TimeSpan.FromHours(1);

    public sealed record TusUploadResult(string FileId, UploadFileResult? Result, string? ErrorCode, string? ErrorMessage);

    private sealed record StoredResult(long ParticipantId, TusUploadResult Value);

    public static IEndpointRouteBuilder MapTusEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapTus(TusPath, CreateConfigurationAsync)
            .RequireAuthorization(ChatPolicies.ChatUser)
            .RequireRateLimiting(RateLimitPolicies.Upload);

        app.MapGet("/api/files/tus-result/{fileId}", async (string fileId, ICurrentUser user, IMemoryCache cache, CancellationToken ct) =>
            {
                var actor = await user.GetActorAsync(ct);
                return cache.TryGetValue(CacheKey(fileId), out StoredResult? stored) && stored is not null && stored.ParticipantId == actor.ParticipantId
                    ? ApiResults.Ok(stored.Value)
                    : Error.NotFound("Chưa có kết quả upload (đang xử lý hoặc đã hết hạn).").ToProblem();
            })
            .RequireAuthorization(ChatPolicies.ChatUser)
            .WithTags("Files")
            .WithName("GetTusUploadResult")
            .Produces<ResponseDto<TusUploadResult>>()
            .ProducesErrors();
        return app;
    }

    private static string CacheKey(string fileId) => $"tus:{fileId}";

    private static Task<DefaultTusConfiguration> CreateConfigurationAsync(HttpContext http)
    {
        var services = http.RequestServices;
        var storage = services.GetRequiredService<IOptions<ApiStorageOptions>>().Value;
        var files = services.GetRequiredService<IOptions<FileOptions>>().Value;
        var tempPath = storage.TusTempPath ?? Path.Combine(Path.GetDirectoryName(storage.RootPath.TrimEnd(Path.DirectorySeparatorChar)) ?? storage.RootPath, "tus-temp");
        Directory.CreateDirectory(tempPath);

        var config = new DefaultTusConfiguration
        {
            Store = new TusDiskStore(tempPath, deletePartialFilesOnConcat: true),
            MaxAllowedUploadSizeInBytesLong = files.MaxVideoBytes,
            Expiration = new SlidingExpiration(TimeSpan.FromHours(24)),
            Events = new Events
            {
                OnAuthorizeAsync = OnAuthorizeAsync,
                OnBeforeCreateAsync = OnBeforeCreateAsync,
                OnCreateCompleteAsync = OnCreateCompleteAsync,
                OnFileCompleteAsync = OnFileCompleteAsync,
            },
        };
        return Task.FromResult(config);
    }

    private static string OwnerKey(string fileId) => $"tus-owner:{fileId}";

    /// <summary>S-10: chỉ người tạo upload được PATCH/HEAD/DELETE; tắt nối file (concatenation).</summary>
    private static async Task OnAuthorizeAsync(AuthorizeContext ctx)
    {
        if (ctx.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            ctx.FailRequest(System.Net.HttpStatusCode.Unauthorized);
            return;
        }

        if (ctx.Intent == IntentType.ConcatenateFiles)
        {
            ctx.FailRequest(System.Net.HttpStatusCode.Forbidden);
            return;
        }

        if (ctx.Intent is IntentType.CreateFile or IntentType.GetOptions)
        {
            return;
        }

        var services = ctx.HttpContext.RequestServices;
        var actor = await services.GetRequiredService<ICurrentUser>().GetActorAsync(ctx.CancellationToken);
        var cache = services.GetRequiredService<IMemoryCache>();
        if (!cache.TryGetValue(OwnerKey(ctx.FileId), out long owner) || owner != actor.ParticipantId)
        {
            ctx.FailRequest(System.Net.HttpStatusCode.NotFound);
        }
    }

    /// <summary>BUG-002: quyền nằm ở <see cref="IFileService.AuthorizeUploadAsync"/> (CheckSend + chặn), endpoint chỉ map kết quả.</summary>
    private static async Task OnBeforeCreateAsync(BeforeCreateContext ctx)
    {
        if (!TryGet(ctx.Metadata, "conversationId", out var raw) || !Guid.TryParse(raw, out var conversationId))
        {
            ctx.FailRequest("Thiếu metadata conversationId.");
            return;
        }

        var services = ctx.HttpContext.RequestServices;
        var actor = await services.GetRequiredService<ICurrentUser>().GetActorAsync(ctx.CancellationToken);
        var allowed = await services.GetRequiredService<IFileService>().AuthorizeUploadAsync(actor, new AuthorizeUploadQuery(conversationId), ctx.CancellationToken);
        if (!allowed.IsSuccess)
        {
            ctx.FailRequest((System.Net.HttpStatusCode)allowed.Error!.ToStatusCode(), allowed.Error!.Code);
        }
    }

    private static async Task OnCreateCompleteAsync(CreateCompleteContext ctx)
    {
        var services = ctx.HttpContext.RequestServices;
        var actor = await services.GetRequiredService<ICurrentUser>().GetActorAsync(ctx.CancellationToken);
        services.GetRequiredService<IMemoryCache>().Set(OwnerKey(ctx.FileId), actor.ParticipantId, TimeSpan.FromHours(24));
    }

    private static async Task OnFileCompleteAsync(FileCompleteContext ctx)
    {
        var services = ctx.HttpContext.RequestServices;
        var ct = ctx.CancellationToken;
        var actor = await services.GetRequiredService<ICurrentUser>().GetActorAsync(ct);
        var file = await ctx.GetFileAsync();
        var metadata = await file.GetMetadataAsync(ct);
        TusUploadResult value;
        if (!TryGet(metadata, "conversationId", out var raw) || !Guid.TryParse(raw, out var conversationId))
        {
            value = new TusUploadResult(ctx.FileId, null, "validation", "Thiếu metadata conversationId.");
        }
        else
        {
            await using var content = await file.GetContentAsync(ct);
            var command = new UploadFileCommand(
                conversationId,
                content,
                TryGet(metadata, "filename", out var name) ? name : null,
                null,
                ParseInt(metadata, "width"),
                ParseInt(metadata, "height"),
                ParseInt(metadata, "durationSec"));
            var result = await services.GetRequiredService<IFileService>().UploadAsync(actor, command, ct);
            value = result.IsSuccess
                ? new TusUploadResult(ctx.FileId, result.Value, null, null)
                : new TusUploadResult(ctx.FileId, null, result.Error!.Code, result.Error.Message);
        }

        services.GetRequiredService<IMemoryCache>().Set(CacheKey(ctx.FileId), new StoredResult(actor.ParticipantId, value), _resultTtl);
        if (ctx.Store is ITusTerminationStore termination)
        {
            await termination.DeleteFileAsync(ctx.FileId, ct);
        }
    }

    private static bool TryGet(IDictionary<string, Metadata> metadata, string key, out string value)
    {
        value = string.Empty;
        if (metadata.TryGetValue(key, out var m) && m is not null)
        {
            value = m.GetString(Encoding.UTF8);
            return !string.IsNullOrWhiteSpace(value);
        }

        return false;
    }

    private static int? ParseInt(IDictionary<string, Metadata> metadata, string key) =>
        TryGet(metadata, key, out var raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
}
