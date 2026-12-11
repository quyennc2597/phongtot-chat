using System.Globalization;

namespace Hdy.Domain.ValueObjects;

/// <summary>
/// Khóa duy nhất cho hội thoại 1-1: "{minParticipantId}:{maxParticipantId}:{ContextType}:{ContextId}".
/// Cùng một cặp người + cùng ngữ cảnh luôn ra cùng một PairKey bất kể ai mở trước.
/// </summary>
public readonly record struct PairKey
{
    private PairKey(string value) => Value = value;

    public string Value { get; }

    public static PairKey Create(long participantA, long participantB, ConversationContext context)
    {
        if (participantA <= 0 || participantB <= 0 || participantA == participantB)
        {
            throw new Exceptions.DomainException(Exceptions.DomainErrors.InvalidPairKey, "PairKey cần hai participant khác nhau.");
        }

        var min = Math.Min(participantA, participantB);
        var max = Math.Max(participantA, participantB);
        var value = string.Create(
            CultureInfo.InvariantCulture,
            $"{min}:{max}:{(byte)context.TypeId}:{context.Id ?? string.Empty}");
        return new PairKey(value);
    }

    /// <summary>
    /// D-050: khóa hội thoại 1-1 giữa hai người dùng = "{min}:{max}" — MỘT hội thoại cho mỗi cặp, mọi phòng / tòa nhà
    /// (mở từ phòng khác chỉ đổi ngữ cảnh). Hội thoại cũ tạo trước D-050 vẫn mang khóa có ngữ cảnh, tìm qua <see cref="LegacyPrefix"/>.
    /// </summary>
    public static PairKey CreateForPair(long participantA, long participantB)
    {
        if (participantA <= 0 || participantB <= 0 || participantA == participantB)
        {
            throw new Exceptions.DomainException(Exceptions.DomainErrors.InvalidPairKey, "PairKey cần hai participant khác nhau.");
        }

        return new PairKey(string.Create(CultureInfo.InvariantCulture, $"{Math.Min(participantA, participantB)}:{Math.Max(participantA, participantB)}"));
    }

    /// <summary>Tiền tố khóa cũ (có ngữ cảnh) của cặp: "{min}:{max}:".</summary>
    public static string LegacyPrefix(long participantA, long participantB) =>
        string.Create(CultureInfo.InvariantCulture, $"{Math.Min(participantA, participantB)}:{Math.Max(participantA, participantB)}:");

    /// <summary>
    /// Hội thoại 1-1 do admin mở là của chung đội hỗ trợ: "0:{targetParticipantId}:{ContextType}:{ContextId}"
    /// (0 = Phòng Tốt Hỗ trợ) → admin nào mở lại cùng người + cùng ngữ cảnh cũng dùng lại hội thoại cũ.
    /// </summary>
    public static PairKey CreateForSupportTeam(long targetParticipantId, ConversationContext context)
    {
        if (targetParticipantId <= 0)
        {
            throw new Exceptions.DomainException(Exceptions.DomainErrors.InvalidPairKey, "PairKey cần participant người nhận hợp lệ.");
        }

        var value = string.Create(
            CultureInfo.InvariantCulture,
            $"0:{targetParticipantId}:{(byte)context.TypeId}:{context.Id ?? string.Empty}");
        return new PairKey(value);
    }

    public override string ToString() => Value;
}
