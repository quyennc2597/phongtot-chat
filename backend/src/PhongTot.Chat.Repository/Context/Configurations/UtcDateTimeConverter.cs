using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PhongTot.Chat.Repository.Context.Configurations;

/// <summary>
/// DB lưu DATETIME2(3) không mang múi giờ → quy ước luôn là UTC.
/// Ghi: đổi Local sang UTC (Unspecified coi như UTC). Đọc: gắn Kind=Utc để serialize ra "Z".
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => ToUtc(v),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
{
    internal static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => value,
    };
}

/// <summary>Phiên bản nullable của <see cref="UtcDateTimeConverter"/>.</summary>
public sealed class NullableUtcDateTimeConverter() : ValueConverter<DateTime?, DateTime?>(
    v => v.HasValue ? UtcDateTimeConverter.ToUtc(v.Value) : v,
    v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
