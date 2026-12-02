using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Api.Endpoints;

/// <summary>Result&lt;T&gt; → HTTP theo mẫu chung <see cref="ResponseDto{T}"/> (lỗi có <c>errorCode</c> ổn định).</summary>
public static class ResultHttp
{
    public static IResult ToHttp<T>(this Result<T> result) =>
        result.IsSuccess ? ApiResults.Ok(result.Value) : result.Error!.ToProblem();

    /// <summary>Thao tác không có dữ liệu trả về → 200, <c>data = null</c> (mẫu chung không dùng 204).</summary>
    public static IResult ToNoContent<T>(this Result<T> result) =>
        result.IsSuccess ? ApiResults.Done() : result.Error!.ToProblem();

    public static int ToStatusCode(this ErrorKind kind) => kind switch
    {
        ErrorKind.Validation => StatusCodes.Status400BadRequest,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };

    /// <summary>Quyết định #24: một số mã lỗi có HTTP riêng (sai định dạng tệp → 415, quá cỡ → 413).</summary>
    public static int ToStatusCode(this Error error) => error.Code switch
    {
        "unsupported_file_type" => StatusCodes.Status415UnsupportedMediaType,
        "file_too_large" => StatusCodes.Status413PayloadTooLarge,
        "invalid_credentials" => StatusCodes.Status401Unauthorized,
        _ => error.Kind.ToStatusCode(),
    };

    public static IResult ToProblem(this Error error, int? statusCode = null) =>
        ApiResults.Fail(statusCode ?? error.ToStatusCode(), error.Code, error.Message);

    /// <summary>Khai báo response lỗi chung cho OpenAPI.</summary>
    public static RouteHandlerBuilder ProducesErrors(this RouteHandlerBuilder builder) =>
        builder.Produces<ResponseDto<object>>(StatusCodes.Status400BadRequest)
            .Produces<ResponseDto<object>>(StatusCodes.Status403Forbidden)
            .Produces<ResponseDto<object>>(StatusCodes.Status404NotFound);
}
