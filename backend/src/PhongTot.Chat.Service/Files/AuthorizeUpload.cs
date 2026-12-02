using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.Service.Files;

/// <summary>
/// Kiểm tra quyền tải tệp lên một hội thoại TRƯỚC khi ghi byte nào xuống đĩa: đọc được, <see cref="ChatPolicy.CheckSend"/>
/// (khóa / hạn chế / bị cấm), không bị chặn. Dùng cho <c>POST /api/files</c> và tus (OnBeforeCreate).
/// </summary>
public sealed record AuthorizeUploadQuery(Guid ConversationId);

public sealed partial class FileService
{
    public async Task<Result<Unit>> AuthorizeUploadAsync(Actor actor, AuthorizeUploadQuery query, CancellationToken ct)
    {
        var conversation = query.ConversationId == Guid.Empty ? null : await conversations.GetByIdAsync(query.ConversationId, ct);
        if (conversation is null || !ChatPolicy.CanRead(actor, conversation))
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        var sender = await participants.FindByIdAsync(actor.ParticipantId, ct);
        if (sender is null)
        {
            return Error.NotFound();
        }

        if (ChatPolicy.CheckSend(actor, sender, conversation) is { } denied)
        {
            return denied;
        }

        if (conversation.TypeId == ConversationType.Direct && conversation.IsMember(sender.Id))
        {
            var other = conversation.Members.First(m => m.ParticipantId != sender.Id).ParticipantId;
            if (await moderation.IsBlockedEitherWayAsync(sender.Id, other, ct))
            {
                return Error.Forbidden(DomainErrors.Blocked, "Không thể gửi tệp: một trong hai người đã chặn người kia.");
            }
        }

        return Unit.Value;
    }
}
