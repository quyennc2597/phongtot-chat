using System.Globalization;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using PhongTot.Chat.Api.Options;

namespace PhongTot.Chat.Api.Middleware;

/// <summary>Ổ lưu file: tạo thư mục nếu chưa có; còn trống dưới 20% → Degraded (cảnh báo).</summary>
public sealed class StorageHealthCheck(IOptions<ApiStorageOptions> options) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var root = options.Value.RootPath;
        try
        {
            Directory.CreateDirectory(root);

            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))!);
            var ratio = drive.TotalSize > 0 ? (double)drive.AvailableFreeSpace / drive.TotalSize : 0;
            var data = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["freeBytes"] = drive.AvailableFreeSpace,
                ["totalBytes"] = drive.TotalSize,
                ["freeRatio"] = Math.Round(ratio, 3),
            };
            var description = string.Create(CultureInfo.InvariantCulture, $"Còn trống {ratio:P1}");
            return Task.FromResult(ratio < options.Value.MinFreeSpaceRatio
                ? HealthCheckResult.Degraded(description, data: data)
                : HealthCheckResult.Healthy(description, data));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("Không đọc được ổ lưu file.", ex));
        }
    }
}

/// <summary>JSON gọn cho /health/ready: trạng thái tổng + từng check (không lộ chi tiết ngoại lệ).</summary>
public static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        var body = new
        {
            status = report.Status.ToString(),
            durationMs = (long)report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.ToDictionary(
                e => e.Key,
                e => new { status = e.Value.Status.ToString(), description = e.Value.Description, data = e.Value.Data },
                StringComparer.Ordinal),
        };
        return context.Response.WriteAsJsonAsync(body);
    }
}
