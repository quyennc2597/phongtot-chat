namespace PhongTot.Chat.Service.Common;

/// <summary>Loại lỗi để tầng Api ánh xạ ra HTTP status.</summary>
public enum ErrorKind
{
    Validation = 1,
    NotFound = 2,
    Forbidden = 3,
    Conflict = 4,
    Unavailable = 5,
}

/// <summary>Lỗi nghiệp vụ có mã ổn định (<see cref="Code"/>) để client xử lý.</summary>
public sealed record Error(string Code, string Message, ErrorKind Kind)
{
    public static Error Validation(string code, string message) => new(code, message, ErrorKind.Validation);

    public static Error NotFound(string message = "Không tìm thấy.") => new("not_found", message, ErrorKind.NotFound);

    public static Error Forbidden(string code, string message) => new(code, message, ErrorKind.Forbidden);

    public static Error Conflict(string code, string message) => new(code, message, ErrorKind.Conflict);

    public static Error Unavailable(string code, string message) => new(code, message, ErrorKind.Unavailable);
}

/// <summary>Kết quả use case: thành công kèm giá trị hoặc lỗi kèm mã. Không ném exception cho lỗi nghiệp vụ thường.</summary>
public readonly record struct Result<T>
{
    private Result(T? value, Error? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result<T> Ok(T value) => new(value, null);

    public static Result<T> Fail(Error error) => new(default, error);

#pragma warning disable CA2225 // Ép kiểu ngầm định giúp service gọn: `return dto;` hoặc `return Error.NotFound();`
    public static implicit operator Result<T>(T value) => Ok(value);

    public static implicit operator Result<T>(Error error) => Fail(error);
#pragma warning restore CA2225
}

/// <summary>Kiểu rỗng cho use case không trả dữ liệu.</summary>
public readonly record struct Unit
{
    public static readonly Unit Value;
}
