namespace PhongTot.Chat.Repository.Context;

/// <summary>
/// Quy ước thời gian: code (domain, API, client) luôn dùng UTC; DB lưu GIỜ MÁY CHỦ (cùng chuẩn với <c>getdate()</c>).
/// Đổi qua lại tại một chỗ: EF value converter + các truy vấn Dapper (tham số và cột đọc ra).
/// Múi giờ = múi giờ của máy chạy app (<see cref="TimeZoneInfo.Local"/>) — đặt app và SQL Server cùng múi giờ (VN, UTC+7).
/// </summary>
public static class DbTime
{
    /// <summary>UTC (hoặc Unspecified coi như UTC) → giờ máy chủ, Kind=Unspecified để ghi xuống DB.</summary>
    public static DateTime ToDb(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
            _ => value,
        };
        if (utc == DateTime.MinValue || utc == DateTime.MaxValue)
        {
            return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
        }

        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local), DateTimeKind.Unspecified);
    }

    public static DateTime? ToDb(DateTime? value) => value is null ? null : ToDb(value.Value);

    /// <summary>Giá trị đọc từ DB (giờ máy chủ) → UTC, Kind=Utc (serialize ra "Z").</summary>
    public static DateTime FromDb(DateTime value)
    {
        if (value.Kind == DateTimeKind.Utc || value == DateTime.MinValue || value == DateTime.MaxValue)
        {
            return DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }

        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), TimeZoneInfo.Local), DateTimeKind.Utc);
    }

    public static DateTime? FromDb(DateTime? value) => value is null ? null : FromDb(value.Value);
}
