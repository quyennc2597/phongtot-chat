using Hdy.Service.Common;
using Hdy.Service.Policies;

namespace Hdy.Service.Files;

/// <summary>URL tải có chữ ký (dl=1, hạn 15 phút) — mobile chuyển cho native tải qua bridge "file:download".</summary>
public sealed record GetDownloadUrlQuery(long AttachmentId);

public sealed record DownloadUrlDto(string Url, string FileName, string Mime, long SizeBytes, DateTime ExpiresAt);

public sealed partial class FileService
{
    public async Task<Result<DownloadUrlDto>> GetDownloadUrlAsync(Actor actor, GetDownloadUrlQuery query, CancellationToken ct)
    {
        var attachment = await attachments.FindByIdAsync(query.AttachmentId, ct);
        if (attachment is null || attachment.StatusId == AttachmentStatus.Deleted)
        {
            return Error.NotFound();
        }

        // Người ngoài hội thoại: 404 (không lộ sự tồn tại của tệp — quyết định #24).
        var conversation = await conversations.GetByIdAsync(attachment.ConversationId, ct);
        if (conversation is null || !ChatPolicy.CanRead(actor, conversation))
        {
            return Error.NotFound();
        }

        if (!await AttachmentAccess.IsVisibleAsync(messages, attachment, actor, ct))
        {
            return Error.NotFound();
        }

        await monitor.RecordIfMonitoringAsync(actor, conversation, "download", ct);
        var lifetime = TimeSpan.FromMinutes(15);
        var ext = Path.GetExtension(attachment.StorageKey);
        var fileName = attachment.OriginalFileName ?? $"phongtot-{attachment.Id}{ext}";
        return new DownloadUrlDto(
            signer.CreateSignedUrl(attachment.StorageKey, actor.ParticipantId, download: true, lifetime),
            fileName,
            attachment.ContentType,
            attachment.SizeBytes,
            clock.UtcNow.Add(lifetime));
    }
}

/// <summary>Ký hàng loạt URL xem (ảnh / thumbnail) cho các key trong Payload tin nhắn.</summary>
public sealed record SignFileUrlsCommand(IReadOnlyList<string> Keys);

public sealed partial class FileService
{
    public async Task<Result<IReadOnlyDictionary<string, string>>> SignFileUrlsAsync(Actor actor, SignFileUrlsCommand command, CancellationToken ct)
    {
        if (command.Keys.Count is 0 or > MaxSignKeys)
        {
            return Error.Validation("validation", $"Cần 1–{MaxSignKeys} key.");
        }

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var allowed = new Dictionary<Guid, bool>();
        foreach (var key in command.Keys.Distinct(StringComparer.Ordinal))
        {
            if (!FileKeyParser.TryGetConversationId(key, out var conversationId))
            {
                continue;
            }

            if (!allowed.TryGetValue(conversationId, out var ok))
            {
                if (allowed.Count >= MaxSignConversations)
                {
                    return Error.Validation("too_many_conversations", $"Tối đa {MaxSignConversations} cuộc trò chuyện mỗi lần.");
                }

                var conversation = await conversations.GetByIdAsync(conversationId, ct);
                ok = conversation is not null && ChatPolicy.CanRead(actor, conversation);
                allowed[conversationId] = ok;
            }

            if (ok && await AttachmentAccess.IsKeyVisibleAsync(attachments, messages, key, actor, ct))
            {
                result[key] = signer.CreateSignedUrl(key, actor.ParticipantId, download: false);
            }
        }

        return result;
    }
}

/// <summary>
/// Lấy ConversationId từ key: "chat/users/{owner}/yyyy/MM/dd/{conversationId:N}/{file}"
/// hoặc key cũ "chat/yyyy/MM/dd/{conversationId:N}/{file}".
/// </summary>
public static class FileKeyParser
{
    public static bool TryGetConversationId(string key, out Guid conversationId)
    {
        conversationId = Guid.Empty;
        if (!StorageKey.TryParse(key, out _))
        {
            return false;
        }

        var parts = key.Split('/');
        return parts.Length switch
        {
            8 when string.Equals(parts[1], StorageKey.UsersSegment, StringComparison.Ordinal) && parts[2].Length > 0
                => Guid.TryParseExact(parts[6], "N", out conversationId),
            6 => Guid.TryParseExact(parts[4], "N", out conversationId),
            _ => false,
        };
    }
}

/// <summary>
/// S-09: tệp đã xoá, hoặc thuộc tin đã bị admin ẩn / người gửi xoá → không cấp / không phát URL (trừ admin).
/// </summary>
public static class AttachmentAccess
{
    public static async Task<bool> IsVisibleAsync(IMessageRepository messages, Attachment attachment, Actor actor, CancellationToken ct)
    {
        if (attachment.StatusId == AttachmentStatus.Deleted)
        {
            return false;
        }

        // Chưa gắn tin (Pending): thành viên đọc được hội thoại thì xem được (quyền hội thoại đã kiểm tra trước đó).
        if (attachment.MessageId is not { } messageId || actor.IsAdmin)
        {
            return true;
        }

        var message = await messages.FindByIdAsync(messageId, ct);
        return message is { IsVisible: true };
    }

    public static async Task<bool> IsKeyVisibleAsync(IAttachmentRepository attachments, IMessageRepository messages, string key, Actor actor, CancellationToken ct)
    {
        var attachment = await attachments.FindByKeyAsync(key, ct);
        return attachment is not null && await IsVisibleAsync(messages, attachment, actor, ct);
    }
}
