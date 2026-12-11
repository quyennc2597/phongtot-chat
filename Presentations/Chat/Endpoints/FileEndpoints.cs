using System.Globalization;
using System.Text;
using Chat.Auth;
using Chat.Options;
using Hdy.Repository.Storage;
using Hdy.Service.Abstractions;
using Hdy.Service.Common;
using Hdy.Service.Files;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using FileOptions = Hdy.Service.Files.FileOptions;

namespace Chat.Endpoints;

/// <summary>
/// Upload (multipart stream — không buffer RAM), ký URL, URL tải cho mobile, phát file có chữ ký (Range, X-Accel-Redirect).
/// Upload video lớn qua tus: xem <see cref="TusEndpoints"/>.
/// </summary>
public static class FileEndpoints
{
    private const int MaxFieldLength = 1024;

    public static IEndpointRouteBuilder MapFileEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/files").RequireAuthorization(ChatPolicies.ChatUser).WithTags("Files");

        api.MapPost("/", UploadAsync)
            .WithName("UploadFile")
            .RequireRateLimiting(RateLimitPolicies.Upload)
            .Accepts<UploadFileForm>("multipart/form-data")
            .Produces<ResponseDto<UploadFileResult>>()
            .ProducesErrors()
            .Produces<ResponseDto<object>>(StatusCodes.Status413PayloadTooLarge);

        // Giới hạn upload từ appsettings "Files" — client dùng để chặn số ảnh mỗi lần chọn.
        api.MapGet("/limits", (IOptions<FileOptions> options) =>
            {
                var o = options.Value;
                return ApiResults.Ok(new FileLimitsDto(Math.Max(1, o.MaxImagesPerPick), o.MaxImageBytes, o.MaxVideoBytes, o.MaxFileBytes));
            })
            .WithName("GetFileLimits")
            .RequireRateLimiting(RateLimitPolicies.Api)
            .Produces<ResponseDto<FileLimitsDto>>();

        api.MapPost("/sign", async (SignFilesRequest body, ICurrentUser user, IFileService files, CancellationToken ct) =>
                (await files.SignFileUrlsAsync(await user.GetActorAsync(ct), new SignFileUrlsCommand(body.Keys ?? []), ct)).ToHttp())
            .WithName("SignFileUrls")
            .RequireRateLimiting(RateLimitPolicies.Api)
            .Produces<ResponseDto<IReadOnlyDictionary<string, string>>>()
            .ProducesErrors();

        api.MapGet("/{attachmentId:long}/download-url", async (long attachmentId, ICurrentUser user, IFileService files, CancellationToken ct) =>
                (await files.GetDownloadUrlAsync(await user.GetActorAsync(ct), new GetDownloadUrlQuery(attachmentId), ct)).ToHttp())
            .WithName("GetDownloadUrl")
            .RequireRateLimiting(RateLimitPolicies.Api)
            .Produces<ResponseDto<DownloadUrlDto>>()
            .ProducesErrors();

        // Không cần JWT: <img>/<video> không gửi header. Quyền kiểm tra bằng chữ ký HMAC gắn với participant (p=) + thành viên hội thoại.
        app.MapGet("/files/{**key}", ServeAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Files)
            .WithTags("Files")
            .WithName("ServeFile")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status206PartialContent)
            .ProducesErrors();

        return app;
    }

    /// <summary>Mô tả form cho OpenAPI. Thứ tự phần: các trường → thumbnail (tuỳ chọn) → file (CUỐI CÙNG).</summary>
    public sealed record UploadFileForm(Guid ConversationId, int? Width, int? Height, int? DurationSec, IFormFile? Thumbnail, IFormFile File);

    private static async Task<IResult> UploadAsync(HttpContext http, ICurrentUser user, IFileService files, IOptions<FileOptions> options, CancellationToken ct)
    {
        var actor = await user.GetActorAsync(ct);
        var sizeFeature = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (sizeFeature is { IsReadOnly: false })
        {
            sizeFeature.MaxRequestBodySize = options.Value.MaxVideoBytes + options.Value.MaxThumbnailBytes + (1024 * 1024);
        }

        if (!MediaTypeHeaderValue.TryParse(http.Request.ContentType, out var mediaType)
            || !mediaType.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase)
            || HeaderUtilities.RemoveQuotes(mediaType.Boundary).Value is not { Length: > 0 and <= 200 } boundary)
        {
            return Error.Validation("invalid_multipart", "Cần multipart/form-data.").ToProblem();
        }

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        MemoryStream? thumbnail = null;
        try
        {
            var reader = new MultipartReader(boundary, http.Request.Body);
            while (await reader.ReadNextSectionAsync(ct) is { } section)
            {
                if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition))
                {
                    continue;
                }

                var name = HeaderUtilities.RemoveQuotes(disposition.Name).Value ?? string.Empty;
                if (!disposition.IsFileDisposition())
                {
                    if (fields.Count < 10)
                    {
                        fields[name] = await ReadFieldAsync(section.Body, ct);
                    }

                    continue;
                }

                if (string.Equals(name, "thumbnail", StringComparison.OrdinalIgnoreCase))
                {
                    thumbnail = await ReadBoundedAsync(section.Body, options.Value.MaxThumbnailBytes, ct);
                    if (thumbnail is null)
                    {
                        return Error.Validation("file_too_large", "Ảnh thu nhỏ quá lớn.").ToProblem();
                    }

                    continue;
                }

                if (!string.Equals(name, "file", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!Guid.TryParse(fields.GetValueOrDefault("conversationId"), out var conversationId))
                {
                    return Error.Validation("validation", "Thiếu conversationId (gửi trước phần file).").ToProblem();
                }

                var fileName = HeaderUtilities.RemoveQuotes(disposition.FileNameStar).Value ?? HeaderUtilities.RemoveQuotes(disposition.FileName).Value;
                var command = new UploadFileCommand(
                    conversationId,
                    section.Body,
                    fileName,
                    thumbnail,
                    ParseInt(fields, "width"),
                    ParseInt(fields, "height"),
                    ParseInt(fields, "durationSec"));
                return (await files.UploadAsync(actor, command, ct)).ToHttp();
            }

            return Error.Validation("missing_file", "Thiếu phần 'file'.").ToProblem();
        }
        finally
        {
            if (thumbnail is not null)
            {
                await thumbnail.DisposeAsync();
            }
        }
    }

    private static async Task<IResult> ServeAsync(
        string key,
        long? p,
        long? exp,
        string? sig,
        int? dl,
        HttpContext http,
        IFileService files,
        IOptions<ApiStorageOptions> storage,
        CancellationToken ct)
    {
        var result = await files.ServeFileAsync(new ServeFileQuery(key, p ?? 0, exp ?? 0, sig ?? string.Empty, dl == 1), ct);
        if (!result.IsSuccess)
        {
            return result.Error!.ToProblem();
        }

        var file = result.Value!;
        http.Response.Headers.CacheControl = "private, max-age=900";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";

        if (storage.Value.UseXAccelRedirect)
        {
            // nginx tự phát file (Range, sendfile) từ location internal trỏ tới RootPath.
            // Key client chứa số điện thoại đã mã hoá → đổi sang đường dẫn thật trên đĩa (header nội bộ, nginx không trả về client).
            var disk = http.RequestServices.GetRequiredService<LocalDiskStorage>();
            http.Response.Headers["X-Accel-Redirect"] = storage.Value.XAccelPrefix.TrimEnd('/') + "/" + disk.ToPhysicalKey(file.Key);
            http.Response.ContentType = file.ContentType;
            if (file.DownloadFileName is not null)
            {
                var cd = new ContentDispositionHeaderValue("attachment");
                cd.SetHttpFileName(file.DownloadFileName);
                http.Response.Headers.ContentDisposition = cd.ToString();
            }

            return Results.Empty;
        }

        if (file.PhysicalPath is null)
        {
            return Error.NotFound().ToProblem();
        }

        // fileDownloadName → Content-Disposition: attachment; filename=…; filename*=UTF-8''…  Hỗ trợ Range.
        return Results.File(file.PhysicalPath, file.ContentType, file.DownloadFileName, enableRangeProcessing: true);
    }

    private static int? ParseInt(Dictionary<string, string> fields, string name) =>
        fields.TryGetValue(name, out var raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static async Task<string> ReadFieldAsync(Stream body, CancellationToken ct)
    {
        var buffer = new char[MaxFieldLength];
        using var reader = new StreamReader(body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: MaxFieldLength, leaveOpen: true);
        var read = await reader.ReadBlockAsync(buffer.AsMemory(), ct);
        return new string(buffer, 0, read).Trim();
    }

    /// <summary>Đọc tối đa <paramref name="max"/> byte vào RAM (chỉ dùng cho thumbnail ≤ 1MB). Vượt → null.</summary>
    private static async Task<MemoryStream?> ReadBoundedAsync(Stream body, long max, CancellationToken ct)
    {
        var ms = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await body.ReadAsync(buffer, ct)) > 0)
        {
            if (ms.Length + read > max)
            {
                await ms.DisposeAsync();
                return null;
            }

            await ms.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        ms.Position = 0;
        return ms;
    }
}
