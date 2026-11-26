using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Exceptions;

namespace PhongTot.Chat.Repository.Entities;

/// <summary>Người tham gia chat. Một tài khoản Phòng Tốt có thể có nhiều participant (mỗi app một bản ghi).</summary>
public sealed class ChatParticipant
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

    public AppType AppType { get; private set; }

    public string DisplayName { get; private set; } = string.Empty;

    public string? AvatarUrl { get; private set; }

    public string? PhoneMasked { get; private set; }

    public ParticipantStatus Status { get; private set; } = ParticipantStatus.Active;

    public DateTime? LastSeenAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public bool IsAdmin => AppType == AppType.Admin;

    public static ChatParticipant Create(string userId, string? userName, AppType appType, string? displayName, string? avatarUrl, string? phone, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(userId) || userId.Length > 64)
        {
            throw new DomainException(DomainErrors.InvalidContent, "UserId không hợp lệ.");
        }

        var participant = new ChatParticipant
        {
            UserId = userId.Trim(),
            AppType = appType,
            CreatedAt = utcNow,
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
        }

        return changed;
    }

    public void Touch(DateTime utcNow) => LastSeenAt = utcNow;

    public void Restrict() => Status = ParticipantStatus.Restricted;

    public void Ban() => Status = ParticipantStatus.Banned;

    public void Activate() => Status = ParticipantStatus.Active;

    /// <summary>Ném lỗi nếu tài khoản đang bị hạn chế / khóa.</summary>
    public void EnsureCanSend()
    {
        if (Status != ParticipantStatus.Active)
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

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
