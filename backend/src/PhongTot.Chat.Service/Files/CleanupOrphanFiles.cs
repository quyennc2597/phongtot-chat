using Microsoft.Extensions.Logging;

namespace PhongTot.Chat.Service.Files;

/// <summary>Job hằng ngày: xoá Attachment Pending quá 24 giờ (upload nhưng không gửi).</summary>
public sealed record CleanupOrphanFilesCommand(int BatchSize = 200);

public sealed partial class FileService
{
    public async Task<int> CleanupOrphanFilesAsync(CleanupOrphanFilesCommand command, CancellationToken ct)
    {
        var cutoff = clock.UtcNow.AddHours(-_options.OrphanHours);
        var total = 0;
        while (!ct.IsCancellationRequested)
        {
            var batch = await attachments.GetPendingOlderThanAsync(cutoff, command.BatchSize, ct);
            if (batch.Count == 0)
            {
                break;
            }

            foreach (var attachment in batch)
            {
                await storage.DeleteAsync(attachment.StorageKey, ct);
                if (attachment.ThumbnailKey is not null)
                {
                    await storage.DeleteAsync(attachment.ThumbnailKey, ct);
                }

                attachment.MarkDeleted();
            }

            await unitOfWork.SaveChangesAsync(ct);
            total += batch.Count;
        }

        LogCleaned(logger, total);
        return total;
    }

    [LoggerMessage(EventId = 3001, Level = LogLevel.Information, Message = "Đã dọn {Count} file mồ côi")]
    private static partial void LogCleaned(ILogger logger, int count);
}
