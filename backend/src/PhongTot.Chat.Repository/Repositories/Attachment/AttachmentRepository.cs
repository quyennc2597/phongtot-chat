using Microsoft.EntityFrameworkCore;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Repository.Repositories;

/// <summary>File đính kèm (chỉ metadata + StorageKey; nội dung nằm trên IFileStorage).</summary>
public interface IAttachmentRepository
{
    Task<Attachment?> FindByIdAsync(long id, CancellationToken ct);

    /// <summary>Tìm theo StorageKey hoặc ThumbnailKey.</summary>
    Task<Attachment?> FindByKeyAsync(string key, CancellationToken ct);

    /// <summary>Attachment Pending tạo trước <paramref name="cutoffUtc"/> (job dọn file mồ côi).</summary>
    Task<IReadOnlyList<Attachment>> GetPendingOlderThanAsync(DateTime cutoffUtc, int take, CancellationToken ct);

    void Add(Attachment attachment);
}

public sealed class AttachmentRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IAttachmentRepository
{
    public Task<Attachment?> FindByIdAsync(long id, CancellationToken ct) =>
        Db.Attachments.FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<Attachment?> FindByKeyAsync(string key, CancellationToken ct) =>
        Db.Attachments.FirstOrDefaultAsync(a => a.StorageKey == key || a.ThumbnailKey == key, ct);

    public async Task<IReadOnlyList<Attachment>> GetPendingOlderThanAsync(DateTime cutoffUtc, int take, CancellationToken ct) =>
        await Db.Attachments
            .Where(a => a.StatusId == AttachmentStatus.Pending && a.CreatedDate < cutoffUtc)
            .OrderBy(a => a.CreatedDate)
            .Take(take)
            .ToListAsync(ct);

    public void Add(Attachment attachment) => Db.Attachments.Add(attachment);
}
