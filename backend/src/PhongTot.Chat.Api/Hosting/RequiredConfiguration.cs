namespace PhongTot.Chat.Api.Hosting;

/// <summary>
/// Kiểm tra cấu hình bắt buộc khi khởi động (ngoài Development): báo MỘT lần đủ mọi khoá còn thiếu và cách đặt,
/// thay vì app dừng lần lượt từng lỗi. Giá trị secret không bao giờ in ra.
/// </summary>
internal static class RequiredConfiguration
{
    public static void EnsureValid(IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            return;
        }

        var missing = new List<string>();
        Require(configuration, missing, "ConnectionStrings:ChatDb", "chuỗi kết nối SQL Server");
        var rs256 = string.Equals(configuration["Jwt:Algorithm"], "RS256", StringComparison.OrdinalIgnoreCase);
        if (rs256)
        {
            Require(configuration, missing, "Jwt:Authority", "URL SSO có JWKS (RS256)");
        }
        else
        {
            Require(configuration, missing, "Jwt:SigningKey", "khoá HS256 = Jwt:Key của pfr-api, ≥ 32 ký tự");
        }

        Require(configuration, missing, "Files:UrlSigningKey", "khoá ký URL file, ≥ 32 ký tự ngẫu nhiên");
        if (!configuration.GetValue<bool>("PhongTot:UseFake"))
        {
            Require(configuration, missing, "PhongTot:ApiBaseUrl", "URL gốc pfr-api");
        }

        if (missing.Count == 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Thiếu cấu hình bắt buộc (môi trường {environment.EnvironmentName}):{Environment.NewLine}"
            + string.Join(Environment.NewLine, missing)
            + Environment.NewLine
            + "Cách đặt (chọn một): (1) chép appsettings.Production.template.json cạnh file .exe thành appsettings.Production.json rồi điền; "
            + "(2) biến môi trường, dấu ':' viết thành '__' (vd ConnectionStrings__ChatDb). "
            + "Chạy thử trên máy dev thì dùng Visual Studio ▶ hoặc scripts\\run-app.cmd (môi trường Development). Xem docs/OPERATIONS.md.");
    }

    private static void Require(IConfiguration configuration, List<string> missing, string key, string meaning)
    {
        var value = configuration[key];
        // Giá trị còn dạng "<...>" của file mẫu = chưa điền.
        if (string.IsNullOrWhiteSpace(value) || value.Contains('<', StringComparison.Ordinal))
        {
            missing.Add($"  - {key}  ({meaning}; biến môi trường {key.Replace(":", "__", StringComparison.Ordinal)})");
        }
    }
}
