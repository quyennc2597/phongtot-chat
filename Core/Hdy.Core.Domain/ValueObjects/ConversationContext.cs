using Hdy.Common.Enums;

namespace Hdy.Domain.ValueObjects;

/// <summary>Ngữ cảnh gắn với hội thoại: phòng, tòa nhà, lịch hẹn, phiếu cọc.</summary>
public sealed record ConversationContext(ContextType TypeId, string? Id, string? Title)
{
    public static readonly ConversationContext None = new(ContextType.None, null, null);

    public static ConversationContext Of(ContextType type, string? id, string? title = null)
    {
        if (type == ContextType.None)
        {
            return None;
        }

        if (string.IsNullOrWhiteSpace(id))
        {
            throw new Exceptions.DomainException(Exceptions.DomainErrors.InvalidContent, "ContextId bắt buộc khi có ContextType.");
        }

        return new ConversationContext(type, id.Trim(), title);
    }
}
