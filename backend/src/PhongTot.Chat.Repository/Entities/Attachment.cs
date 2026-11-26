using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Exceptions;
using PhongTot.Chat.Repository.ValueObjects;

namespace PhongTot.Chat.Repository.Entities;

/// <summary>File đính kèm. DB chỉ lưu StorageKey; nội dung nằm trên IFileStorage.</summary>
public sealed class Attachment
{
    private Attachment()
    {
    }

    public long Id { get; private set; }

    public Guid ConversationId { get; private set; }

    /// <summary>NULL = chưa gắn vào tin (mồ côi), job dọn sau 24h.</summary>
    public long? MessageId { get; private set; }

    public long UploaderParticipantId { get; private set; }

    public string StorageKey { get; private set; } = string.Empty;

    public string? ThumbnailKey { get; private set; }

    public string ContentType { get; private set; } = string.Empty;

    public string? OriginalFileName { get; private set; }

    public long SizeBytes { get; private set; }

    public int? Width { get; private set; }

    public int? Height { get; private set; }

    public int? DurationSec { get; private set; }

    public byte[] Sha256 { get; private set; } = [];

    public AttachmentStatus Status { get; private set; } = AttachmentStatus.Pending;

    public DateTime CreatedAt { get; private set; }

    public static Attachment CreatePending(
        Guid conversationId,
        long uploaderParticipantId,
        StorageKey key,
        string contentType,
        string? originalFileName,
        long sizeBytes,
        byte[] sha256,
        DateTime utcNow)
    {
        if (sha256.Length != 32)
        {
            throw new DomainException(DomainErrors.InvalidContent, "SHA-256 phải 32 byte.");
        }

        return new Attachment
        {
            ConversationId = conversationId,
            UploaderParticipantId = uploaderParticipantId,
            StorageKey = key.Value,
            ContentType = contentType,
            OriginalFileName = SanitizeFileName(originalFileName),
            SizeBytes = sizeBytes,
            Sha256 = sha256,
            CreatedAt = utcNow,
        };
    }

    public void SetMediaInfo(int? width, int? height, int? durationSec, StorageKey? thumbnailKey)
    {
        Width = width is > 0 ? width : null;
        Height = height is > 0 ? height : null;
        DurationSec = durationSec is >= 0 ? durationSec : null;
        ThumbnailKey = thumbnailKey?.Value;
    }

    public void AttachTo(Message message, long participantId)
    {
        if (UploaderParticipantId != participantId || ConversationId != message.ConversationId)
        {
            throw new DomainException(DomainErrors.NotAllowed, "Tệp không thuộc cuộc trò chuyện này.");
        }

        if (Status != AttachmentStatus.Pending)
        {
            throw new DomainException(DomainErrors.AlreadyHandled, "Tệp đã được gắn vào tin khác.");
        }

        MessageId = message.Id;
        Status = AttachmentStatus.Attached;
    }

    public void MarkDeleted() => Status = AttachmentStatus.Deleted;

    private static string? SanitizeFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var file = Path.GetFileName(name.Replace('\\', '/'));
        var clean = new string(file.Where(c => !char.IsControl(c) && c is not ('"' or '/' or ':' or '*' or '?' or '<' or '>' or '|')).ToArray()).Trim();
        if (clean.Length == 0)
        {
            return null;
        }

        return clean.Length <= 200 ? clean : clean[^200..];
    }
}
