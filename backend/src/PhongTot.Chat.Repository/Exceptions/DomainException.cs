namespace PhongTot.Chat.Repository.Exceptions;

/// <summary>Vi phạm quy tắc nghiệp vụ. <see cref="Code"/> là mã lỗi ổn định trả về client.</summary>
public sealed class DomainException : Exception
{
    public DomainException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public DomainException()
        : this("domain_error", "Domain rule violated.")
    {
    }

    public DomainException(string message)
        : this("domain_error", message)
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = "domain_error";
    }

    public string Code { get; }
}
