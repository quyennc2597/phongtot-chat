using System.Globalization;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin;

/// <summary>
/// (Admin) "Bỏ qua" cảnh báo tự động trên một tin: xoá FlagReason; nếu trong 200 tin gần nhất không còn tin bị gắn cờ
/// thì bỏ cờ hội thoại (hết khỏi "Bị gắn cờ"). Ghi audit <c>message.dismiss_flag</c>.
/// </summary>
public sealed record DismissMessageFlagCommand(long MessageId);

public sealed partial class AdminService
{
    public async Task<Result<Unit>> DismissMessageFlagAsync(Actor actor, DismissMessageFlagCommand command, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        var message = command.MessageId > 0 ? await messages.FindByIdAsync(command.MessageId, ct) : null;
        if (message is null)
        {
            return Error.NotFound("Không tìm thấy tin nhắn.");
        }

        if (message.FlagReason is null)
        {
            return Unit.Value;
        }

        var reason = message.FlagReason;
        message.ClearFlag();

        var conversation = await conversations.GetByIdAsync(message.ConversationId, ct);
        var recent = await messages.GetPageAsync(message.ConversationId, null, DismissFlagScanLimit, includeModeration: true, ct);
        var stillFlagged = recent.Any(m => m.Id != message.Id && m.FlagReason is not null);
        if (conversation is not null && !stillFlagged)
        {
            conversation.Unflag();
        }

        audit.Record(actor, AdminActions.DismissFlag, AuditTargets.Message, message.Id.ToString(CultureInfo.InvariantCulture), new
        {
            conversationId = message.ConversationId,
            flagReason = reason,
            conversationUnflagged = !stillFlagged,
        });
        await unitOfWork.SaveChangesAsync(ct);

        await notifier.AdminInboxUpdatedAsync(message.ConversationId, ct);
        return Unit.Value;
    }
}
