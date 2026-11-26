using FluentValidation;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin;

/// <summary>
/// (Admin) Đổi trạng thái tài khoản chat: Active / Restricted (không gửi được tin) / Banned.
/// <c>ForceLogout</c> (hoặc Banned) → phát "forceLogout" tới mọi kết nối của người đó.
/// </summary>
public sealed record RestrictParticipantCommand(long ParticipantId, ParticipantStatus Status, string? Reason, bool ForceLogout);

public sealed record ParticipantStateDto(long ParticipantId, ParticipantStatus Status);

public sealed class RestrictParticipantValidator : AbstractValidator<RestrictParticipantCommand>
{
    public RestrictParticipantValidator()
    {
        RuleFor(x => x.ParticipantId).GreaterThan(0);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed partial class AdminService
{
    public async Task<Result<ParticipantStateDto>> RestrictParticipantAsync(Actor actor, RestrictParticipantCommand command, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        if (await restrictValidator.CheckAsync(command, ct) is { } invalid)
        {
            return invalid;
        }

        var participant = await participants.FindByIdAsync(command.ParticipantId, ct);
        if (participant is null)
        {
            return Error.NotFound("Không tìm thấy người dùng.");
        }

        if (participant.IsAdmin)
        {
            return Error.Validation("cannot_restrict_admin", "Không hạn chế được tài khoản quản trị.");
        }

        var previous = participant.Status;
        switch (command.Status)
        {
            case ParticipantStatus.Restricted:
                participant.Restrict();
                break;
            case ParticipantStatus.Banned:
                participant.Ban();
                break;
            default:
                participant.Activate();
                break;
        }

        var forceLogout = command.ForceLogout || command.Status == ParticipantStatus.Banned;
        audit.Record(actor, AdminActions.RestrictParticipant, AuditTargets.Participant, participant.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), new
        {
            from = previous,
            to = participant.Status,
            reason = command.Reason,
            forceLogout,
        });
        await unitOfWork.SaveChangesAsync(ct);

        if (forceLogout)
        {
            await notifier.ForceLogoutAsync(participant.Id, command.Status == ParticipantStatus.Banned ? "banned" : "restricted", ct);
        }

        return new ParticipantStateDto(participant.Id, participant.Status);
    }
}
