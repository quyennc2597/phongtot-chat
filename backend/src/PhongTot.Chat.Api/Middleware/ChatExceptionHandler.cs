using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PhongTot.Chat.Api.Auth;
using PhongTot.Chat.Api.Endpoints;
using PhongTot.Chat.Repository.Exceptions;
using PhongTot.Chat.Repository.Storage;

namespace PhongTot.Chat.Api.Middleware;

/// <summary>
/// Ngoại lệ → ProblemDetails có <c>code</c> (ổn định cho client). Không đưa stack trace / nội dung tin ra ngoài.
/// Lỗi nghiệp vụ thường đi qua Result&lt;T&gt;; handler này chỉ bắt phần còn lại.
/// </summary>
public sealed partial class ChatExceptionHandler(IProblemDetailsService problems, ILogger<ChatExceptionHandler> logger) : IExceptionHandler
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

        httpContext.Response.StatusCode = status;
        var details = new ProblemDetails
        {
            Status = status,
            Title = title,
            Type = $"https://chat.phongtot.com/errors/{code}",
        };
        details.Extensions["code"] = code;
        details.Extensions["traceId"] = httpContext.TraceIdentifier;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = details, Exception = exception });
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
