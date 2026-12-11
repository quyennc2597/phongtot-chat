using Hdy.Common.Enums;
using Hdy.Domain.Exceptions;

namespace Hdy.Domain.Entities;

/// <summary>Người tham gia chat. Một tài khoản Phòng Tốt có thể có nhiều participant (mỗi app một bản ghi).</summary>
public sealed class ChatParticipant : AuditableEntity
{
    private const string DefaultName = "Người dùng Phòng Tốt";

    private ChatParticipant()
    {
    }

    public long Id { get; private set; }

    /// <summary>Claim <c>sub</c>/<c>nameid</c> của JWT Phòng Tốt (Id tài khoản bên pfr-api).</summary>
    public string UserId { get; private set; } = string.Empty;

    /// <summary>Claim <c>unique_name</c> (tên đăng nhập pfr-api) — dùng để gọi /User/GetProfile?userName=.</summary>
    public string? UserName { get; private set; }

    public AppType AppTypeId { get; private set; }

    public string DisplayName { get; private set; } = string.Empty;

    public string? AvatarUrl { get; private set; }

    public string? PhoneMasked { get; private set; }

    /// <summary>Số điện thoại đầy đủ (chỉ chữ số, tối đa 15). Chỉ admin xem; dùng làm thư mục lưu file (đường dẫn xem đã mã hóa).</summary>
    public string? Phone { get; private set; }

    public ParticipantStatus StatusId { get; private set; } = ParticipantStatus.Active;

    public DateTime? LastSeenAt { get; private set; }

    public bool IsAdmin => AppTypeId == AppType.Admin;

    public static ChatParticipant Create(string userId, string? userName, AppType appType, string? displayName, string? avatarUrl, string? phone, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(userId) || userId.Length > 64)
        {
            throw new DomainException(DomainErrors.InvalidContent, "UserId không hợp lệ.");
        }

        var participant = new ChatParticipant
        {
            UserId = userId.Trim(),
            AppTypeId = appType,
            CreatedDate = utcNow,
            LastSeenAt = utcNow,
        };
        participant.UpdateProfile(userName, displayName, avatarUrl, phone);
        return participant;
    }

    /// <summary>Cập nhật hồ sơ lấy từ claim JWT hoặc pfr-api. Bỏ qua giá trị rỗng. Trả về true nếu có thay đổi.</summary>
    public bool UpdateProfile(string? userName, string? displayName, string? avatarUrl, string? phone)
    {
        var changed = false;
        if (!string.IsNullOrWhiteSpace(userName))
        {
            var login = Truncate(userName.Trim(), 100);
            changed |= !string.Equals(login, UserName, StringComparison.Ordinal);
            UserName = login;
        }

        if (!string.IsNullOrWhiteSpace(displayName))
        {
            var name = Truncate(displayName.Trim(), 150);
            changed |= !string.Equals(name, DisplayName, StringComparison.Ordinal);
            DisplayName = name;
        }
        else if (DisplayName.Length == 0)
        {
            DisplayName = DefaultName;
            changed = true;
        }

        if (!string.IsNullOrWhiteSpace(avatarUrl))
        {
            var avatar = Truncate(avatarUrl.Trim(), 500);
            changed |= !string.Equals(avatar, AvatarUrl, StringComparison.Ordinal);
            AvatarUrl = avatar;
        }

        if (!string.IsNullOrWhiteSpace(phone))
        {
            var masked = MaskPhone(phone);
            changed |= !string.Equals(masked, PhoneMasked, StringComparison.Ordinal);
            PhoneMasked = masked;

            var digits = NormalizePhone(phone);
            if (digits is not null)
            {
                changed |= !string.Equals(digits, Phone, StringComparison.Ordinal);
                Phone = digits;
            }
        }

        return changed;
    }

    /// <summary>
    /// UserId tạm khi pfr-api chỉ cho biết UserName (vd. <c>/User/GetProfile</c> không trả Id): <c>un:&lt;username&gt;</c>.
    /// Lần đầu tài khoản đó đăng nhập chat (JWT có <c>nameid</c>), <see cref="LinkUserId"/> gắn Id thật vào đúng bản ghi này.
    /// </summary>
    public const string PendingUserIdPrefix = "un:";

    public static string PendingUserId(string userName) => PendingUserIdPrefix + userName.Trim().ToLowerInvariant();

    public bool HasPendingUserId => UserId.StartsWith(PendingUserIdPrefix, StringComparison.Ordinal);

    /// <summary>Gắn Id thật (claim <c>nameid</c>) cho participant đang dùng UserId tạm. Đã có Id thật → không đổi.</summary>
    public bool LinkUserId(string userId)
    {
        if (!HasPendingUserId || string.IsNullOrWhiteSpace(userId) || userId.Length > 64)
        {
            return false;
        }

        UserId = userId.Trim();
        return true;
    }

    public void Touch(DateTime utcNow) => LastSeenAt = utcNow;

    public void Restrict() => StatusId = ParticipantStatus.Restricted;

    public void Ban() => StatusId = ParticipantStatus.Banned;

    public void Activate() => StatusId = ParticipantStatus.Active;

    /// <summary>Ném lỗi nếu tài khoản đang bị hạn chế / khóa.</summary>
    public void EnsureCanSend()
    {
        if (StatusId != ParticipantStatus.Active)
        {
            throw new DomainException(DomainErrors.ParticipantRestricted, "Tài khoản đang bị hạn chế nhắn tin.");
        }
    }

    /// <summary>Che số điện thoại: 0901234812 → "090•••• 812".</summary>
    public static string MaskPhone(string phone)
    {
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length < 7)
        {
            return "•••";
        }

        return string.Concat(digits.AsSpan(0, 3), "•••• ", digits.AsSpan(digits.Length - 3));
    }

    /// <summary>Chuẩn hoá số điện thoại: chỉ giữ chữ số; ngoài 7–15 chữ số → null.</summary>
    public static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        return digits.Length is >= 7 and <= 15 ? digits : null;
    }

    /// <summary>
    /// Khoá so sánh số điện thoại: <see cref="NormalizePhone"/> rồi quy đầu số quốc gia Việt Nam về số 0
    /// (<c>+84 912 345 678</c> ≡ <c>0912345678</c>). Không hợp lệ → null.
    /// </summary>
    public static string? CanonicalPhone(string? phone)
    {
        var digits = NormalizePhone(phone);
        return digits is { Length: 11 } && digits.StartsWith("84", StringComparison.Ordinal) ? "0" + digits[2..] : digits;
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
