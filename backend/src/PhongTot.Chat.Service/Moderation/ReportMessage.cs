using FluentValidation;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.Service.Moderation;

/// <summary>Báo cáo một tin nhắn (menu "…" → Báo cáo, App Store Guideline 1.2). Chỉ thành viên hội thoại được báo cáo.</summary>
public sealed record ReportMessageCommand(long MessageId, ReportReason Reason, string? Note);

public sealed record ReportMessageResult(long ReportId);

public sealed class ReportMessageValidator : AbstractValidator<ReportMessageCommand>
{
    public ReportMessageValidator()
    {
        RuleFor(x => x.MessageId).GreaterThan(0);
        RuleFor(x => x.Reason).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed partial class ModerationService
{
    public async Task<Result<ReportMessageResult>> ReportAsync(Actor actor, ReportMessageCommand command, CancellationToken ct)
    {
        if (await reportValidator.CheckAsync(command, ct) is { } invalid)
        {
            return invalid;
        }

        var message = await messages.FindByIdAsync(command.MessageId, ct);
        var conversation = message is null ? null : await conversations.GetByIdAsync(message.ConversationId, ct);
        if (message is null || conversation is null || !conversation.IsMember(actor.ParticipantId))
        {
            return Error.NotFound("Không tìm thấy tin nhắn.");
        }

        if (!ChatPolicy.CanReport(actor, conversation, message))
        {
            return Error.Validation("cannot_report", "Không thể báo cáo tin này.");
        }

        var report = MessageReport.Create(message.Id, actor.ParticipantId, command.Reason, command.Note, clock.UtcNow);
        moderation.AddReport(report);
        await unitOfWork.SaveChangesAsync(ct);
        return new ReportMessageResult(report.Id);
    }
}
