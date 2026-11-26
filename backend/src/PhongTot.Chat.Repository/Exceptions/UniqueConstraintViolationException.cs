namespace PhongTot.Chat.Repository.Exceptions;

/// <summary>Vi phạm unique index (vd. trùng ClientMsgId, trùng PairKey) do ghi đồng thời.</summary>
public sealed class UniqueConstraintViolationException : Exception
{
    public UniqueConstraintViolationException()
    {
    }

    public UniqueConstraintViolationException(string message)
        : base(message)
    {
    }

    public UniqueConstraintViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
