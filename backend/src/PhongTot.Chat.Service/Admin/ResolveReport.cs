using System.Globalization;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin;

/// <summary>(Admin) Xử lý báo cáo: chấp nhận (có thể ẩn tin luôn) hoặc bác bỏ.</summary>
public sealed record ResolveReportCommand(long ReportId, bool Accepted, bool HideMessage);

public sealed record ReportStateDto(long ReportId, ReportStatus StatusId, bool MessageHidden);

public sealed partial class AdminService
{
    public async Task<Result<ReportStateDto>> ResolveReportAsync(Actor actor, ResolveReportCommand command, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        var report = command.ReportId > 0 ? await moderation.FindReportAsync(command.ReportId, ct) : null;
        var admin = await participants.FindByIdAsync(actor.ParticipantId, ct);
        if (report is null || admin is null)
        {
            return Error.NotFound("Không tìm thấy báo cáo.");
        }

        var hidden = false;
        Conversation? conversation = null;
        try
        {
            report.Resolve(admin, command.Accepted, clock.UtcNow);
            if (command.Accepted && command.HideMessage)
            {
                var message = await messages.FindByIdAsync(report.MessageId, ct);
                if (message is { IsVisible: true })
                {
                    message.Hide(admin, clock.UtcNow);
                    hidden = true;
                    conversation = await conversations.GetByIdAsync(message.ConversationId, ct);
                    conversation?.OnMessageHidden(message);
                }
            }
        }
        catch (DomainException ex)
        {
            return Error.Conflict(ex.Code, ex.Message);
        }

        audit.Record(actor, AdminActions.ResolveReport, AuditTargets.Report, report.Id.ToString(CultureInfo.InvariantCulture), new
        {
            messageId = report.MessageId,
            accepted = command.Accepted,
            messageHidden = hidden,
        });
        await unitOfWork.SaveChangesAsync(ct);

        if (hidden)
        {
            await ModerationPublisher.PublishMessageUpdatedAsync(messages, notifier, report.MessageId, ct);
            if (conversation is not null)
            {
                await notifier.ConversationUpdatedAsync(conversation.Id, conversation.Members.Select(m => m.ParticipantId).ToList(), ct);
            }
        }

        return new ReportStateDto(report.Id, report.StatusId, hidden);
    }
}
