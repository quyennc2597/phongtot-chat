using Hdy.Repository.Storage;
using Hdy.Service.Common;

namespace Hdy.Service.Files;

/// <summary>
/// Upload ảnh / file nhỏ / video (tus gọi lại method này khi xong). Stream thẳng xuống đĩa, không buffer RAM.
/// Server KHÔNG xử lý ảnh/video. Ảnh: chỉ lưu MỘT file (client đã nén) — dùng cho cả ô tin nhắn lẫn xem lớn.
/// Video: client gửi kèm ảnh bìa (thumbnail). File lưu theo người tải lên (xem <see cref="StorageKey"/>).
/// </summary>
public sealed record UploadFileCommand(
    Guid ConversationId,
    Stream Content,
    string? OriginalFileName,
    Stream? Thumbnail,
    int? Width,
    int? Height,
    int? DurationSec);

public sealed record UploadFileResult(long AttachmentId, string Key, string? ThumbKey, string ContentType, long SizeBytes, string Url, string? ThumbUrl);

public sealed partial class FileService
{
    public async Task<Result<UploadFileResult>> UploadAsync(Actor actor, UploadFileCommand command, CancellationToken ct)
    {
        // CheckSend (khóa / hạn chế / cấm) + chặn — trước khi ghi byte nào xuống đĩa.
        var allowed = await AuthorizeUploadAsync(actor, new AuthorizeUploadQuery(command.ConversationId), ct);
        if (!allowed.IsSuccess)
        {
            return allowed.Error!;
        }

        // Thư mục theo người gửi: số điện thoại (key client chỉ chứa bản mã hoá); chưa có số → id{participantId}.
        var uploader = await participants.FindByIdAsync(actor.ParticipantId, ct);
        var owner = storagePaths.OwnerSegment(actor.ParticipantId, uploader?.Phone);

        var main = await StoreAsync(owner, command.ConversationId, command.Content, kindFilter: null, ct);
        if (!main.IsSuccess)
        {
            return main.Error!;
        }

        var (key, detected, stored) = main.Value!;
        StorageKey? thumbKey = null;
        // Chỉ video mới có ảnh bìa riêng; ảnh gửi kèm thumbnail (client cũ) bị bỏ qua → không sinh file thứ 2.
        if (command.Thumbnail is not null && detected.Kind == FileKind.Video)
        {
            var thumb = await StoreAsync(owner, command.ConversationId, command.Thumbnail, FileKind.Image, ct, _options.MaxThumbnailBytes);
            if (!thumb.IsSuccess)
            {
                await storage.DeleteAsync(key.Value, ct);
                return thumb.Error!;
            }

            thumbKey = thumb.Value!.Key;
        }

        var attachment = Attachment.CreatePending(command.ConversationId, actor.ParticipantId, key, detected.ContentType, command.OriginalFileName, stored.SizeBytes, stored.Sha256, clock.UtcNow);
        attachment.SetMediaInfo(command.Width, command.Height, command.DurationSec, thumbKey);
        attachments.Add(attachment);
        await unitOfWork.SaveChangesAsync(ct);

        return new UploadFileResult(
            attachment.Id,
            attachment.StorageKey,
            attachment.ThumbnailKey,
            attachment.ContentType,
            attachment.SizeBytes,
            signer.CreateSignedUrl(attachment.StorageKey, actor.ParticipantId, download: false),
            attachment.ThumbnailKey is null ? null : signer.CreateSignedUrl(attachment.ThumbnailKey, actor.ParticipantId, download: false));
    }

    private async Task<Result<(StorageKey Key, DetectedFile Detected, StoredFile Stored)>> StoreAsync(
        string owner, Guid conversationId, Stream content, FileKind? kindFilter, CancellationToken ct, long? maxOverride = null)
    {
        var header = new byte[FileSignature.HeaderLength];
        var read = 0;
        while (read < header.Length)
        {
            var n = await content.ReadAsync(header.AsMemory(read), ct);
            if (n == 0)
            {
                break;
            }

            read += n;
        }

        var detected = FileSignature.Detect(header.AsSpan(0, read));
        if (detected is null || (kindFilter is not null && detected.Kind != kindFilter))
        {
            return Error.Validation("unsupported_file_type", "Định dạng tệp không được hỗ trợ (chỉ jpg, png, webp, heic, mp4, mov, pdf).");
        }

        var max = maxOverride ?? _options.MaxFor(detected.Kind);
        var key = StorageKey.Build(owner, conversationId, clock.UtcNow, Guid.NewGuid(), detected.Extension);
        try
        {
            await using var stream = new PrefixedReadStream(header, read, content);
            var stored = await storage.SaveAsync(key.Value, stream, max, ct);
            return (key, detected, stored);
        }
        catch (FileTooLargeException)
        {
            return Error.Validation("file_too_large", $"Tệp vượt quá {max / 1024 / 1024}MB.");
        }
    }
}
