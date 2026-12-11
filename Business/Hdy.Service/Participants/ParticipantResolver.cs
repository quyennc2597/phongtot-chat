using Hdy.Service.Abstractions;
using Hdy.Service.Common;

namespace Hdy.Service.Participants;

/// <summary>
/// Tham chiếu tới người nhận: theo ParticipantId, hoặc theo UserId pfr-api + AppType,
/// hoặc chỉ UserName + AppType (pfr-api /Building/Detail chỉ trả UserName — quyết định #18),
/// hoặc chỉ số điện thoại + AppType (app gửi SĐT môi giới — tra pfr-api, phải khớp đúng một tài khoản).
/// </summary>
public sealed record ParticipantRef(long? ParticipantId, string? UserId, AppType? AppTypeId, string? UserName = null, string? Phone = null);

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

        var byPhone = string.IsNullOrWhiteSpace(target.UserId) && string.IsNullOrWhiteSpace(target.UserName) && !string.IsNullOrWhiteSpace(target.Phone);
        if (target.AppTypeId is null || (string.IsNullOrWhiteSpace(target.UserId) && string.IsNullOrWhiteSpace(target.UserName) && !byPhone))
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

        // Tra DB chat TRƯỚC (người nhận đã từng đăng nhập / đã được nhắn): không cần gọi pfr-api.
        // Bản ghi participant của app này chỉ được tạo khi đã xác thực vai trò (JWT khi đăng nhập, hoặc Roles từ pfr-api bên dưới).
        if (string.IsNullOrWhiteSpace(target.UserId))
        {
            var local = await FindLocalAsync(target, byPhone, ct);
            if (local is not null)
            {
                await FillPhoneAsync(local, ct);
                return local;
            }
        }

        // Chưa có trong DB chat → hỏi pfr-api lấy hồ sơ + vai trò rồi tạo participant.
        var knownUserId = string.IsNullOrWhiteSpace(target.UserId) ? null : target.UserId;
        var profile = byPhone
            ? await directory.FindByPhoneAsync(target.AppTypeId.Value, target.Phone!, ct)
            : await directory.GetProfileAsync(knownUserId, target.UserName, ct);
        if (profile is null && !byPhone && !string.IsNullOrWhiteSpace(target.UserName))
        {
            // GetProfile lỗi / không trả Id (vd. token dịch vụ không đọc được hồ sơ) → thử tìm kiếm theo UserName, khớp chính xác.
            profile = await directory.FindByUserNameAsync(target.AppTypeId.Value, target.UserName, ct);
        }

        if (profile is null)
        {
            return Error.NotFound("Không tìm thấy tài khoản trên hệ thống Phòng Tốt.");
        }

        // pfr-api GetProfile không trả Id → chỉ biết UserName: tra participant theo UserName, chưa có thì tạo với UserId tạm
        // (ChatParticipant.PendingUserId) — tài khoản đó đăng nhập chat lần đầu sẽ được gắn Id thật (EnsureParticipant).
        var userName = profile.UserName ?? target.UserName;
        var noId = string.IsNullOrWhiteSpace(profile.UserId);
        if (noId && string.IsNullOrWhiteSpace(userName))
        {
            return Error.NotFound("Không tìm thấy tài khoản trên hệ thống Phòng Tốt.");
        }

        if (string.IsNullOrWhiteSpace(target.UserId))
        {
            var known = noId
                ? await participants.FindByUserNameAsync(userName!, target.AppTypeId.Value, ct)
                : await participants.FindByUserAsync(profile.UserId, target.AppTypeId.Value, ct);
            if (known is not null)
            {
                return known;
            }
        }

        if (!profile.Apps.Contains(target.AppTypeId.Value))
        {
            return Error.Validation("invalid_target_role", "Tài khoản không có vai trò được chọn.");
        }

        var newUserId = noId ? ChatParticipant.PendingUserId(userName!) : profile.UserId;
        var participant = ChatParticipant.Create(newUserId, userName, target.AppTypeId.Value, profile.DisplayName, profile.AvatarUrl, profile.Phone, clock.UtcNow);
        participants.Add(participant);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return participant;
        }
        catch (UniqueConstraintViolationException)
        {
            unitOfWork.ClearTracking();
            var raced = await participants.FindByUserAsync(newUserId, target.AppTypeId.Value, ct);
            return raced is null ? Error.Conflict("conflict", "Vui lòng thử lại.") : raced;
        }
    }

    /// <summary>Người nhận trong DB chat chưa có số (token khi họ đăng nhập không có số) → lấy từ hồ sơ pfr-api, lưu lại.</summary>
    private async Task FillPhoneAsync(ChatParticipant participant, CancellationToken ct)
    {
        if (participant.Phone is not null || string.IsNullOrWhiteSpace(participant.UserName))
        {
            return;
        }

        var profile = await directory.GetProfileAsync(null, participant.UserName, ct);
        if (participant.UpdateProfile(null, null, null, profile?.Phone))
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
    }

    private async Task<ChatParticipant?> FindLocalAsync(ParticipantRef target, bool byPhone, CancellationToken ct)
    {
        var appType = target.AppTypeId!.Value;
        if (!byPhone)
        {
            return await participants.FindByUserNameAsync(target.UserName!, appType, ct);
        }

        var key = ChatParticipant.CanonicalPhone(target.Phone);
        if (key is null)
        {
            return null;
        }

        // DB lưu chữ số như pfr-api trả (09… hoặc 849…) → hỏi cả hai dạng; trùng nhiều người → không đoán, để pfr-api quyết.
        string[] forms = key.StartsWith('0') ? [key, "84" + key[1..]] : [key];
        var hits = await participants.FindByPhoneAsync(forms, appType, ct);
        return hits.Count == 1 ? hits[0] : null;
    }
}
