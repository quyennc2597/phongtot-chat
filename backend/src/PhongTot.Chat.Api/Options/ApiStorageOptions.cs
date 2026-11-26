namespace PhongTot.Chat.Api.Options;

/// <summary>
/// Phần cấu hình "Storage" mà tầng Api cần (Api chỉ tham chiếu tầng Service).
/// Đường dẫn tương đối được đổi thành tuyệt đối theo ContentRoot trong Program.cs.
/// </summary>
public sealed class ApiStorageOptions
{
    public const string SectionName = "Storage";

    public string RootPath { get; set; } = "storage/files";

    /// <summary>Thư mục tạm của tus. Mặc định {thư mục cha của RootPath}/tus-temp.</summary>
    public string? TusTempPath { get; set; }

    /// <summary>true (sau nginx): GET /files trả <c>X-Accel-Redirect: {XAccelPrefix}{StorageKey}</c> thay vì tự stream.</summary>
    public bool UseXAccelRedirect { get; set; }

    public string XAccelPrefix { get; set; } = "/protected-files/";

    /// <summary>Health check cảnh báo khi dung lượng trống dưới tỉ lệ này.</summary>
    public double MinFreeSpaceRatio { get; set; } = 0.2;
}
