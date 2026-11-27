using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Api.Endpoints;

/// <summary>Result&lt;T&gt; → HTTP. Lỗi → ProblemDetails có <c>code</c> ổn định.</summary>
public static class ResultHttp
{
    public static IResult ToHttp<T>(this Result<T> result) =>
        result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();

    public static IResult ToNoContent<T>(this Result<T> result) =>
        result.IsSuccess ? TypedResults.NoContent() : result.Error!.ToProblem();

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
        TypedResults.Problem(
            title: error.Message,
            statusCode: statusCode ?? error.ToStatusCode(),
            type: $"https://chat.phongtot.com/errors/{error.Code}",
            extensions: new Dictionary<string, object?>(StringComparer.Ordinal) { ["code"] = error.Code });

    /// <summary>Khai báo response lỗi chung cho OpenAPI.</summary>
    public static RouteHandlerBuilder ProducesErrors(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
