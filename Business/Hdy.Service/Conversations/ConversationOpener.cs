using Hdy.Service.Abstractions;
using Hdy.Service.Common;
using Hdy.Service.Policies;

namespace Hdy.Service.Conversations;

/// <summary>
/// Mở-hoặc-tạo hội thoại 1-1 theo PairKey (dùng chung cho người dùng và admin).
/// Đảm bảo duy nhất cho mỗi cặp người + ngữ cảnh kể cả khi hai bên mở cùng lúc.
/// </summary>
public sealed class ConversationOpener(IConversationRepository conversations, IUnitOfWork unitOfWork, IRoomCatalog rooms, IRealtimeNotifier notifier, IClock clock)
{
    /// <param name="inAppFallback">D-051: trong app không có người nhận mặc định phù hợp → được nhắn <see cref="RoleProfile.InAppFallback"/> của phòng.</param>
    public async Task<Result<Conversation>> OpenDirectAsync(ChatParticipant sender, ChatParticipant target, ContextType contextType, string? contextId, bool inAppFallback, CancellationToken ct)
    {
        var policyError = ChatPolicy.CheckStartDirect(sender, target, inAppFallback);
        if (policyError is not null)
        {
            return policyError;
        }

        var context = await BuildContextAsync(contextType, contextId, ct);
        // Admin mở: khóa chung của đội hỗ trợ (0:{target}:…) để mọi admin dùng lại cùng một hội thoại.
        // Hai người dùng (D-050): một hội thoại cho mỗi cặp — mở từ phòng / tòa nhà khác chỉ đổi ngữ cảnh.
        var pairKey = sender.IsAdmin
            ? PairKey.CreateForSupportTeam(target.Id, context)
            : PairKey.CreateForPair(sender.Id, target.Id);

        var existing = sender.IsAdmin
            ? await conversations.FindByPairKeyAsync(pairKey.Value, ct)
            : await conversations.FindDirectByPairAsync(sender.Id, target.Id, ct);
        if (existing is not null)
        {
            if (!sender.IsAdmin && existing.SwitchContext(context))
            {
                await unitOfWork.SaveChangesAsync(ct);
                await notifier.ConversationUpdatedAsync(existing.Id, existing.Members.Select(m => m.ParticipantId).ToList(), ct);
            }

            return existing;
        }

        var conversation = Conversation.StartDirect(sender, target, context, clock.UtcNow);
        conversations.Add(conversation);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintViolationException)
        {
            unitOfWork.ClearTracking();
            var raced = sender.IsAdmin
                ? await conversations.FindByPairKeyAsync(pairKey.Value, ct)
                : await conversations.FindDirectByPairAsync(sender.Id, target.Id, ct);
            return raced is null ? Error.Conflict("conflict", "Vui lòng thử lại.") : raced;
        }

        await notifier.JoinConversationAsync(conversation.Id, [sender.Id, target.Id], ct);
        return conversation;
    }

    public async Task<Result<Conversation>> OpenSupportAsync(ChatParticipant requester, ContextType contextType, string? contextId, CancellationToken ct)
    {
        if (!ChatPolicy.CanStartSupport(requester.AppTypeId))
        {
            return Error.Forbidden("policy_denied", "Không thể mở hội thoại hỗ trợ.");
        }

        var context = await BuildContextAsync(contextType, contextId, ct);
        // D-043: mỗi người một hội thoại với Phòng Tốt Hỗ trợ — mở từ phòng / tòa nhà khác thì đổi ngữ cảnh, không tạo hội thoại mới.
        var existing = await conversations.FindOpenSupportAsync(requester.Id, ct);
        if (existing is not null)
        {
            if (existing.SwitchContext(context))
            {
                await unitOfWork.SaveChangesAsync(ct);
                await notifier.ConversationUpdatedAsync(existing.Id, existing.Members.Select(m => m.ParticipantId).ToList(), ct);
                await notifier.AdminInboxUpdatedAsync(existing.Id, ct);
            }

            return existing;
        }

        var conversation = Conversation.StartSupport(requester, context, clock.UtcNow);
        conversations.Add(conversation);
        await unitOfWork.SaveChangesAsync(ct);
        await notifier.JoinConversationAsync(conversation.Id, [requester.Id], ct);
        await notifier.AdminInboxUpdatedAsync(conversation.Id, ct);
        return conversation;
    }

    /// <summary>Lưu sẵn tiêu đề ngữ cảnh (ContextTitle) để chat vẫn hiển thị đúng khi pfr-api lỗi.</summary>
    private async Task<ConversationContext> BuildContextAsync(ContextType type, string? id, CancellationToken ct)
    {
        if (type == ContextType.None || string.IsNullOrWhiteSpace(id))
        {
            return ConversationContext.None;
        }

        string? title = null;
        if (type == ContextType.Room)
        {
            var room = await rooms.GetRoomAsync(id, ct);
            title = room is null ? null : JoinTitle(room.BuildingName, room.RoomTitle);
        }
        else if (type == ContextType.Building)
        {
            title = (await rooms.GetBuildingAsync(id, ct))?.BuildingName;
        }

        return ConversationContext.Of(type, id, title);
    }

    private static string JoinTitle(string building, string? room) =>
        string.IsNullOrWhiteSpace(room) ? building : $"{building} · {room}";
}
