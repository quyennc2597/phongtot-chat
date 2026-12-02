using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Participants;

/// <summary>
/// Tham chiếu tới người nhận: theo ParticipantId, hoặc theo UserId pfr-api + AppType,
/// hoặc chỉ UserName + AppType (pfr-api /Building/Detail chỉ trả UserName — quyết định #18).
/// </summary>
public sealed record ParticipantRef(long? ParticipantId, string? UserId, AppType? AppTypeId, string? UserName = null);

/// <summary>
/// Tìm hoặc tạo ChatParticipant cho người nhận. Nếu người nhận chưa từng mở chat,
/// lấy hồ sơ từ pfr-api và kiểm tra tài khoản thật sự có vai trò (app) đó.
/// </summary>
public sealed class ParticipantResolver(IParticipantRepository participants, IUnitOfWork unitOfWork, IUserDirectory directory, IClock clock)
{
    public async Task<Result<ChatParticipant>> ResolveAsync(ParticipantRef target, CancellationToken ct)
    {
        if (target.ParticipantId is { } id)
        {
            var byId = await participants.FindByIdAsync(id, ct);
            return byId is null ? Error.NotFound("Không tìm thấy người nhận.") : byId;
        }

        if (target.AppTypeId is null || (string.IsNullOrWhiteSpace(target.UserId) && string.IsNullOrWhiteSpace(target.UserName)))
        {
            return Error.Validation("invalid_target", "Cần targetParticipantId hoặc targetUserId + appType.");
        }

        if (!string.IsNullOrWhiteSpace(target.UserId))
        {
            var existing = await participants.FindByUserAsync(target.UserId, target.AppTypeId.Value, ct);
            if (existing is not null)
            {
                return existing;
            }
        }

        // Chỉ có UserName → hỏi pfr-api để lấy UserId (nameid) rồi mới tra / tạo participant.
        var profile = await directory.GetProfileAsync(string.IsNullOrWhiteSpace(target.UserId) ? null : target.UserId, target.UserName, ct);
        if (profile is null || string.IsNullOrWhiteSpace(profile.UserId))
        {
            return Error.NotFound("Không tìm thấy tài khoản trên hệ thống Phòng Tốt.");
        }

        if (string.IsNullOrWhiteSpace(target.UserId))
        {
            var byResolvedId = await participants.FindByUserAsync(profile.UserId, target.AppTypeId.Value, ct);
            if (byResolvedId is not null)
            {
                return byResolvedId;
            }
        }

        if (!profile.Apps.Contains(target.AppTypeId.Value))
        {
            return Error.Validation("invalid_target_role", "Tài khoản không có vai trò được chọn.");
        }

        var participant = ChatParticipant.Create(profile.UserId, profile.UserName, target.AppTypeId.Value, profile.DisplayName, profile.AvatarUrl, profile.Phone, clock.UtcNow);
        participants.Add(participant);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return participant;
        }
        catch (UniqueConstraintViolationException)
        {
            unitOfWork.ClearTracking();
            var raced = await participants.FindByUserAsync(profile.UserId, target.AppTypeId.Value, ct);
            return raced is null ? Error.Conflict("conflict", "Vui lòng thử lại.") : raced;
        }
    }
}
