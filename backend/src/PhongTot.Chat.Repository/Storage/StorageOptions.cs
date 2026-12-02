namespace PhongTot.Chat.Repository.Storage;

/// <summary>Cấu hình "Storage". RootPath đặt NGOÀI wwwroot (ổ/phân vùng riêng).</summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Thư mục gốc lưu file (tuyệt đối hoặc tương đối với ContentRoot).</summary>
    public string RootPath { get; set; } = "storage/files";

    /// <summary>Thư mục tạm của tus (upload từng phần). Mặc định {RootPath}/../tus-temp.</summary>
    public string? TusTempPath { get; set; }

    /// <summary>
    /// true (sau nginx): GET /files trả header <c>X-Accel-Redirect: {XAccelPrefix}{StorageKey}</c> thay vì tự stream.
    /// IIS không hỗ trợ → để false.
    /// </summary>
    public bool UseXAccelRedirect { get; set; }

    /// <summary>Location <c>internal</c> của nginx trỏ tới RootPath.</summary>
    public string XAccelPrefix { get; set; } = "/protected-files/";

    /// <summary>Tiền tố URL công khai, vd. "https://chat.phongtot.com". Rỗng → URL tương đối "/files/...".</summary>
    public string PublicBaseUrl { get; set; } = string.Empty;

    /// <summary>Cảnh báo health check khi dung lượng trống dưới tỉ lệ này.</summary>
    public double MinFreeSpaceRatio { get; set; } = 0.2;
}
