using FluentValidation;

namespace PhongTot.Chat.Service.Common;

/// <summary>Chạy validator FluentValidation và đổi lỗi đầu tiên thành <see cref="Error"/> (null nếu hợp lệ).</summary>
public static class ValidationExtensions
{
    public static async Task<Error?> CheckAsync<T>(this IValidator<T> validator, T instance, CancellationToken ct)
    {
        var result = await validator.ValidateAsync(instance, ct);
        return result.IsValid ? null : Error.Validation("validation", result.Errors[0].ErrorMessage);
    }
}
