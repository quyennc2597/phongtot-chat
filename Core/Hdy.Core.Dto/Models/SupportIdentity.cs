namespace Hdy.Dto.Models;

/// <summary>Tên hiển thị chung cho mọi admin khi nói chuyện với người dùng.</summary>
public static class SupportIdentity
{
    public const string DisplayName = "Phòng Tốt Hỗ trợ";

    /// <summary>
    /// Số hotline cố định của "Phòng Tốt Hỗ trợ" (appsettings <c>Support:Phone</c>) — mọi người dùng đều thấy và gọi được
    /// (nút gọi / <c>nav:call</c>), thay vì số của nhân viên admin đang trả lời. Null = không cấu hình.
    /// </summary>
    public static string? Phone { get; private set; }

    /// <summary>Gọi một lần lúc khởi động (Program.cs).</summary>
    public static void Configure(string? phone) => Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
}
