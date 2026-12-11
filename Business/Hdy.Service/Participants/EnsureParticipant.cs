using FluentValidation;
using Hdy.Service.Common;

namespace Hdy.Service.Participants;

/// <summary>
/// Ánh xạ người dùng JWT (UserId, AppType) → ChatParticipants (upsert). Gọi khi request / kết nối Hub.
/// Hồ sơ (tên, avatar, SĐT) lấy từ claim; thiếu tên thì gọi pfr-api qua <see cref="Abstractions.IUserDirectory"/>.
/// </summary>
public sealed record EnsureParticipantCommand(string UserId, string? UserName, AppType AppTypeId, string? DisplayName, string? AvatarUrl, string? Phone);

public sealed class EnsureParticipantValidator : AbstractValidator<EnsureParticipantCommand>
{
    public EnsureParticipantValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().MaximumLength(64);
        RuleFor(x => x.AppTypeId).IsInEnum();
    }
}

public sealed partial class ParticipantService
{
    public async Task<Result<Actor>> EnsureParticipantAsync(EnsureParticipantCommand command, CancellationToken ct)
    {
        var validation = await ensureValidator.ValidateAsync(command, ct);
        if (!validation.IsValid)
        {
            return Error.Validation("invalid_identity", validation.Errors[0].ErrorMessage);
        }

        var participant = await participants.FindByUserAsync(command.UserId, command.AppTypeId, ct);
        if (participant is null && !string.IsNullOrWhiteSpace(command.UserName))
        {
            // Đã có người nhắn tới tài khoản này khi chỉ biết UserName (UserId tạm "un:…") → gắn Id thật, giữ nguyên hội thoại.
            var pending = await participants.FindByUserAsync(ChatParticipant.PendingUserId(command.UserName), command.AppTypeId, ct);
            if (pending is not null && pending.LinkUserId(command.UserId))
            {
                await unitOfWork.SaveChangesAsync(ct);
                participant = pending;
            }
        }

        var displayName = command.DisplayName;
        if (participant is null && string.IsNullOrWhiteSpace(displayName))
        {
            var profile = await directory.GetProfileAsync(command.UserId, command.UserName, ct);
            displayName = profile?.DisplayName;
        }

        if (participant is null)
        {
            participant = ChatParticipant.Create(command.UserId, command.UserName, command.AppTypeId, displayName, command.AvatarUrl, command.Phone, clock.UtcNow);
            participants.Add(participant);
            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (UniqueConstraintViolationException)
            {
                // Hai kết nối đồng thời cùng tạo participant: lấy bản đã có.
                unitOfWork.ClearTracking();
                participant = await participants.FindByUserAsync(command.UserId, command.AppTypeId, ct);
                if (participant is null)
                {
                    throw;
                }
            }
        }
        else
        {
            var changed = participant.UpdateProfile(command.UserName, displayName, command.AvatarUrl, command.Phone);
            if (changed || participant.LastSeenAt is null || clock.UtcNow - participant.LastSeenAt.Value > TimeSpan.FromMinutes(5))
            {
                participant.Touch(clock.UtcNow);
                await unitOfWork.SaveChangesAsync(ct);
            }
        }

        // Token không có số điện thoại (claim phone_number / mobile rỗng) và DB chưa có → lấy từ hồ sơ pfr-api
        // để người chat cùng thấy số / bấm gọi được. Lỗi pfr-api không chặn đăng nhập chat.
        if (participant.Phone is null && string.IsNullOrWhiteSpace(command.Phone) && !string.IsNullOrWhiteSpace(command.UserName))
        {
            var profile = await directory.GetProfileAsync(command.UserId, command.UserName, ct);
            if (participant.UpdateProfile(null, null, null, profile?.Phone))
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
        }

        if (participant.StatusId == ParticipantStatus.Banned)
        {
            return Error.Forbidden("participant_banned", "Tài khoản đã bị khóa khỏi Phòng Tốt Chat.");
        }

        return new Actor(participant.Id, participant.UserId, participant.AppTypeId, participant.DisplayName, participant.StatusId);
    }
}
