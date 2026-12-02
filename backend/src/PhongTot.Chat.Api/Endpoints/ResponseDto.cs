namespace PhongTot.Chat.Api.Endpoints;

/// <summary>
/// Mẫu response CHUNG cho mọi API HTTP JSON (D-036) — thành công, lỗi nghiệp vụ, lỗi ngoại lệ, 401/403/404/429 đều trả mẫu này.
/// Cùng tên trường với <c>ServiceResponse</c> của pfr-api. HTTP status thật vẫn giữ (trùng <see cref="StatusCode"/>).
/// Không bọc: tải file (<c>/files</c>), giao thức upload tus, <c>/health</c>, sự kiện realtime SignalR.
/// </summary>
public sealed record ResponseDto<T>
{
    public bool IsSuccess { get; init; }

    /// <summary>Trùng HTTP status: 200, 201, 400, 401, 403, 404, 409, 429, 500…</summary>
    public int StatusCode { get; init; }

    /// <summary>Mã lỗi ổn định cho client ("not_member", "file_too_large"…); null khi thành công.</summary>
    public string? ErrorCode { get; init; }

    /// <summary>Thông báo tiếng Việt hiển thị được cho người dùng.</summary>
    public string? Message { get; init; }

    /// <summary>Dữ liệu; null khi lỗi hoặc API không có dữ liệu trả về.</summary>
    public T? Data { get; init; }

    /// <summary>Lỗi theo từng trường (validate); null nếu không có.</summary>
    public IReadOnlyList<FieldError>? Errors { get; init; }

    /// <summary>Mã tra log (= X-Correlation-Id).</summary>
    public string? TraceId { get; init; }
}

public sealed record FieldError(string Field, string Message);

/// <summary>Tạo response theo <see cref="ResponseDto{T}"/>. TraceId gắn lúc ghi response (từ <c>HttpContext.TraceIdentifier</c>).</summary>
public static class ApiResults
{
    public static IResult Ok<T>(T data, string? message = null) => new ApiResponseResult<T>(StatusCodes.Status200OK, data, null, message, null);

    /// <summary>API không có dữ liệu trả về (trước đây 204) → 200, <c>data = null</c>.</summary>
    public static IResult Done(string? message = null) => new ApiResponseResult<object>(StatusCodes.Status200OK, null, null, message, null);

    public static IResult Created<T>(string location, T data) => new ApiResponseResult<T>(StatusCodes.Status201Created, data, null, null, null, location);

    public static IResult Fail(int statusCode, string errorCode, string message, IReadOnlyList<FieldError>? errors = null) =>
        new ApiResponseResult<object>(statusCode, null, errorCode, message, errors);
}

internal sealed class ApiResponseResult<T>(int statusCode, T? data, string? errorCode, string? message, IReadOnlyList<FieldError>? errors, string? location = null)
    : IResult, IStatusCodeHttpResult
{
    public int? StatusCode => statusCode;

    public Task ExecuteAsync(HttpContext httpContext)
    {
        if (location is not null)
        {
            httpContext.Response.Headers.Location = location;
        }

        var body = new ResponseDto<T>
        {
            IsSuccess = statusCode is >= 200 and < 300,
            StatusCode = statusCode,
            ErrorCode = errorCode,
            Message = message,
            Data = data,
            Errors = errors,
            TraceId = httpContext.TraceIdentifier,
        };
        return TypedResults.Json(body, statusCode: statusCode).ExecuteAsync(httpContext);
    }
}
