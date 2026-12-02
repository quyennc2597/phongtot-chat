using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.Service.Files;

/// <summary>
/// Phát file qua URL có chữ ký. Chữ ký gắn với participant (p=) nên server kiểm tra được người xem là thành viên
/// hội thoại ngay cả khi thẻ &lt;img&gt; không gửi kèm JWT.
/// </summary>
public sealed record ServeFileQuery(string Key, long ParticipantId, long Exp, string Sig, bool Download);

public sealed record ServeFileResult(string Key, string ContentType, string? DownloadFileName, string? PhysicalPath);

public sealed partial class FileService
{
    public async Task<Result<ServeFileResult>> ServeFileAsync(ServeFileQuery query, CancellationToken ct)
    {
        if (!signer.Validate(query.Key, query.ParticipantId, query.Exp, query.Sig, query.Download))
        {
            return Error.Forbidden("invalid_signature", "Liên kết đã hết hạn hoặc không hợp lệ.");
        }

        if (!FileKeyParser.TryGetConversationId(query.Key, out var conversationId))
        {
            return Error.NotFound();
        }

        var viewer = await participants.FindByIdAsync(query.ParticipantId, ct);
        var conversation = await conversations.GetByIdAsync(conversationId, ct);
        if (viewer is null || conversation is null)
        {
            return Error.NotFound();
        }

        if (viewer.StatusId == ParticipantStatus.Banned)
        {
            return Error.Forbidden("participant_banned", "Tài khoản đã bị khóa khỏi Phòng Tốt Chat.");
        }

        var actor = new Actor(viewer.Id, viewer.UserId, viewer.AppTypeId, viewer.DisplayName, viewer.StatusId);
        if (!ChatPolicy.CanRead(actor, conversation))
        {
            return Error.Forbidden(DomainErrors.NotMember, "Bạn không phải thành viên cuộc trò chuyện.");
        }

        if (!await storage.ExistsAsync(query.Key, ct))
        {
            return Error.NotFound();
        }

        var ext = Path.GetExtension(query.Key).TrimStart('.');
        var contentType = ext switch
        {
            "jpg" => "image/jpeg",
            "png" => "image/png",
            "webp" => "image/webp",
            "heic" => "image/heic",
            "mp4" => "video/mp4",
            "mov" => "video/quicktime",
            "pdf" => "application/pdf",
            _ => "application/octet-stream",
        };

        var attachment = await attachments.FindByKeyAsync(query.Key, ct);
        if (attachment is null || !await AttachmentAccess.IsVisibleAsync(messages, attachment, actor, ct))
        {
            return Error.NotFound();
        }

        var fileName = query.Download ? attachment.OriginalFileName ?? Path.GetFileName(query.Key) : null;

        return new ServeFileResult(query.Key, contentType, fileName, storage.TryGetPhysicalPath(query.Key));
    }
}
