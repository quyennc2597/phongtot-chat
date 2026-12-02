using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PhongTot.Chat.Repository.Context.Configurations;

/// <summary>
/// Code dùng UTC, DB lưu giờ máy chủ (<see cref="DbTime"/>). Ghi: UTC → giờ máy chủ. Đọc: giờ máy chủ → UTC (Kind=Utc, serialize ra "Z").
/// EF áp converter này cả cho tham số so sánh với cột (vd <c>a.CreatedDate &lt; cutoffUtc</c>).
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => DbTime.ToDb(v),
    v => DbTime.FromDb(v))
{
}

/// <summary>Phiên bản nullable của <see cref="UtcDateTimeConverter"/>.</summary>
public sealed class NullableUtcDateTimeConverter() : ValueConverter<DateTime?, DateTime?>(
    v => DbTime.ToDb(v),
    v => DbTime.FromDb(v));
