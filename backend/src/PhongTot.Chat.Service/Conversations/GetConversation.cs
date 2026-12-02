using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.Service.Conversations;

/// <summary>Chi tiết hội thoại: thông tin người bên kia, trạng thái đọc của các thành viên (để hiện "Đã xem").</summary>
public sealed record GetConversationQuery(Guid ConversationId);

public sealed record ConversationDetailDto(ConversationListItemDto Conversation, IReadOnlyList<MemberReadStateDto> ReadStates, bool CanSend);

public sealed partial class ConversationService
{
    public async Task<Result<ConversationDetailDto>> GetAsync(Actor actor, GetConversationQuery query, CancellationToken ct)
    {
        var conversation = await conversations.GetByIdAsync(query.ConversationId, ct);
        if (conversation is null || !ChatPolicy.CanRead(actor, conversation))
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        var dto = await conversations.GetItemAsync(query.ConversationId, actor.ParticipantId, actor.IsAdmin, ct);
        if (dto is null)
        {
            return Error.NotFound();
        }

        var counterpart = dto.Counterpart.ParticipantId > 0
            ? dto.Counterpart with { IsOnline = presence.IsOnline(dto.Counterpart.ParticipantId) }
            : dto.Counterpart with { IsOnline = true };
        var reads = await conversations.GetReadStatesAsync(query.ConversationId, ct);
        await monitor.RecordIfMonitoringAsync(actor, conversation, "conversation", ct);
        return new ConversationDetailDto(dto with { Counterpart = counterpart }, reads, await CanSendNowAsync(actor, conversation, ct));
    }

    /// <summary>canSend phản ánh đủ: khóa, hạn chế, chặn (không chỉ quyền theo vai trò).</summary>
    private async Task<bool> CanSendNowAsync(Actor actor, Conversation conversation, CancellationToken ct)
    {
        var sender = await participants.FindByIdAsync(actor.ParticipantId, ct);
        if (sender is null || ChatPolicy.CheckSend(actor, sender, conversation) is not null)
        {
            return false;
        }

        if (conversation.TypeId != ConversationType.Direct || !conversation.IsMember(sender.Id))
        {
            return true;
        }

        var other = conversation.Members.First(m => m.ParticipantId != sender.Id).ParticipantId;
        return !await moderation.IsBlockedEitherWayAsync(sender.Id, other, ct);
    }
}
