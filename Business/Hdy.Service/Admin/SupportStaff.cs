using Hdy.Service.Abstractions;
using Hdy.Service.Common;

namespace Hdy.Service.Admin;

/// <summary>Danh sách nhân viên hỗ trợ cho "Chuyển cho nhân viên khác" (D-047) — lấy từ ChatParticipants của chat, không gọi pfr-api.</summary>
public interface ISupportStaffService
{
    Task<Result<IReadOnlyList<SupportStaffDto>>> GetAsync(Actor actor, CancellationToken ct);
}

/// <inheritdoc cref="ISupportStaffService" />
public sealed class SupportStaffService(IParticipantRepository participants, IPresenceTracker presence) : ISupportStaffService
{
    public async Task<Result<IReadOnlyList<SupportStaffDto>>> GetAsync(Actor actor, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        var staff = await participants.GetSupportStaffAsync(ct);

        // Đang trực tuyến lên trước, rồi theo tên (repository đã xếp theo tên; OrderBy ổn định).
        IReadOnlyList<SupportStaffDto> result = staff
            .Select(s => s with { IsOnline = presence.IsOnline(s.ParticipantId), IsMe = s.ParticipantId == actor.ParticipantId })
            .OrderByDescending(s => s.IsOnline)
            .ToList();
        return Result<IReadOnlyList<SupportStaffDto>>.Ok(result);
    }
}
