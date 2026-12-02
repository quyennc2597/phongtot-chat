using Microsoft.AspNetCore.Diagnostics;
using PhongTot.Chat.Api.Auth;
using PhongTot.Chat.Api.Endpoints;
using PhongTot.Chat.Repository.Exceptions;
using PhongTot.Chat.Repository.Storage;

namespace PhongTot.Chat.Api.Middleware;

/// <summary>
/// MỌI ngoại lệ chưa bắt → <see cref="ResponseDto{T}"/> (mẫu chung, D-036) với <c>errorCode</c> ổn định cho client.
/// Không đưa stack trace / nội dung tin ra ngoài; lỗi 5xx ghi log kèm traceId. Lỗi nghiệp vụ thường đi qua Result&lt;T&gt;.
/// </summary>
public sealed partial class ChatExceptionHandler(ILogger<ChatExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code, title) = exception switch
        {
            ChatAuthException auth => (
                auth.Error.Code is "unauthenticated" or "invalid_identity" ? StatusCodes.Status401Unauthorized : auth.Error.Kind.ToStatusCode(),
                auth.Error.Code,
                auth.Error.Message),
            DomainException domain => (StatusCodes.Status409Conflict, domain.Code, domain.Message),
            UniqueConstraintViolationException => (StatusCodes.Status409Conflict, "conflict", "Dữ liệu vừa thay đổi, vui lòng thử lại."),
            System.Data.Common.DbException or TimeoutException => (StatusCodes.Status503ServiceUnavailable, "database_unavailable", "Hệ thống đang bận, vui lòng thử lại sau."),
            FileTooLargeException => (StatusCodes.Status413PayloadTooLarge, "file_too_large", "Tệp quá lớn."),
            BadHttpRequestException bad => (bad.StatusCode, bad.StatusCode == StatusCodes.Status413PayloadTooLarge ? "payload_too_large" : "bad_request", "Yêu cầu không hợp lệ."),
            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested => (499, "client_closed", "Client đã huỷ yêu cầu."),
            _ => (StatusCodes.Status500InternalServerError, "server_error", "Có lỗi xảy ra, vui lòng thử lại sau."),
        };

        if (status >= 500)
        {
            LogUnhandled(logger, exception, httpContext.Request.Method, httpContext.Request.Path.Value ?? string.Empty);
        }

        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        await ApiResults.Fail(status, code, title).ExecuteAsync(httpContext);
        return true;
    }

    [LoggerMessage(EventId = 9101, Level = LogLevel.Error, Message = "Lỗi không xử lý {Method} {Path}")]
    private static partial void LogUnhandled(ILogger logger, Exception ex, string method, string path);
}

/// <summary>
/// CorrelationId cho mỗi request: nhận header <c>X-Correlation-Id</c> hợp lệ hoặc sinh mới; trả lại trong response
/// và gắn vào log (Serilog LogContext).
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].FirstOrDefault();
        var id = incoming is { Length: > 0 and <= 64 } && incoming.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            ? incoming
            : Guid.NewGuid().ToString("N");
        context.TraceIdentifier = id;
        context.Response.Headers[HeaderName] = id;
        using (Serilog.Context.LogContext.PushProperty("CorrelationId", id))
        {
            await next(context);
        }
    }
}

/// <summary>
/// Lỗi HTTP KHÔNG có body (401/403 của xác thực JWT, 404 sai đường dẫn, 405, 415…) dưới <c>/api</c>, <c>/dev</c>
/// → ghi <see cref="ResponseDto{T}"/> để client luôn nhận đúng mẫu chung. Response đã có body thì bỏ qua.
/// </summary>
public static class ApiStatusCodePages
{
    public static Task WriteAsync(StatusCodeContext context)
    {
        var http = context.HttpContext;
        if (!http.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) && !http.Request.Path.StartsWithSegments("/dev", StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        var status = http.Response.StatusCode;
        var (code, message) = status switch
        {
            StatusCodes.Status400BadRequest => ("bad_request", "Yêu cầu không hợp lệ."),
            StatusCodes.Status401Unauthorized => ("unauthenticated", "Chưa đăng nhập hoặc phiên đăng nhập đã hết hạn."),
            StatusCodes.Status403Forbidden => ("forbidden", "Bạn không có quyền thực hiện thao tác này."),
            StatusCodes.Status404NotFound => ("not_found", "Không tìm thấy."),
            StatusCodes.Status405MethodNotAllowed => ("method_not_allowed", "Phương thức không được hỗ trợ."),
            StatusCodes.Status413PayloadTooLarge => ("payload_too_large", "Dữ liệu gửi lên quá lớn."),
            StatusCodes.Status415UnsupportedMediaType => ("unsupported_media_type", "Định dạng dữ liệu không được hỗ trợ."),
            StatusCodes.Status429TooManyRequests => ("rate_limited", "Bạn thao tác quá nhanh, vui lòng thử lại sau."),
            >= 500 => ("server_error", "Có lỗi xảy ra, vui lòng thử lại sau."),
            _ => ("http_" + status.ToString(System.Globalization.CultureInfo.InvariantCulture), "Yêu cầu không thành công."),
        };
        return ApiResults.Fail(status, code, message).ExecuteAsync(http);
    }
}
