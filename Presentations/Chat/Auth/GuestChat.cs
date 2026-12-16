using System.Text;
using System.Text.RegularExpressions;

namespace Chat.Auth;

/// <summary>
/// Cấu hình "GuestChat" — khách chưa có tài khoản nhập số điện thoại là chat được ngay (ADR-0027).
/// Khách KHÔNG được đăng nhập vào tài khoản Phòng Tốt của số đó: mỗi lần nhập là một danh tính khách mới (<c>guest-…</c>),
/// gắn với trình duyệt qua cookie phiên — nhập số của người khác không đọc được tin nhắn của họ.
/// </summary>
public sealed class GuestChatOptions
{
    public const string SectionName = "GuestChat";

    public bool Enabled { get; set; } = true;

    /// <summary>Hạn phiên khách (ngày) — quay lại trong thời gian này vẫn thấy hội thoại cũ trên cùng trình duyệt.</summary>
    public int SessionDays { get; set; } = 30;

    public TimeSpan SessionLifetime() => TimeSpan.FromDays(Math.Clamp(SessionDays, 1, 90));

    /// <summary>
    /// Hạn cookie "ghi nhớ khách" (ngày): thoát ra rồi nhập lại ĐÚNG số đó trên CÙNG trình duyệt → dùng lại khách cũ (hội thoại cũ).
    /// 0 = tắt (mỗi lần nhập số là khách mới như ADR-0027 ban đầu).
    /// </summary>
    public int RememberDays { get; set; } = 180;

    public TimeSpan? RememberLifetime() => RememberDays <= 0 ? null : TimeSpan.FromDays(Math.Min(RememberDays, 365));
}

/// <summary>Kiểm tra / chuẩn hoá số điện thoại và tên khách nhập.</summary>
public static partial class GuestIdentity
{
    public const string UserIdPrefix = "guest-";
    public const int MaxNameLength = 60;

    /// <summary>Số di động Việt Nam: bỏ khoảng trắng . - ( ), đổi +84 / 84 → 0, phải là 0[35789] + 8 chữ số. Sai → null.</summary>
    public static string? NormalizePhone(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Length > 30)
        {
            return null;
        }

        var digits = Separators().Replace(input.Trim(), string.Empty);
        if (digits.StartsWith('+'))
        {
            digits = digits[1..];
        }

        if (digits.StartsWith("84", StringComparison.Ordinal) && digits.Length == 11)
        {
            digits = "0" + digits[2..];
        }

        return MobilePhone().IsMatch(digits) ? digits : null;
    }

    /// <summary>Tên khách tự nhập (không bắt buộc): bỏ ký tự điều khiển, gộp khoảng trắng, tối đa 60 ký tự. Rỗng → null.</summary>
    public static string? CleanName(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var sb = new StringBuilder(input.Length);
        foreach (var ch in input.Trim())
        {
            if (!char.IsControl(ch))
            {
                sb.Append(char.IsWhiteSpace(ch) ? ' ' : ch);
            }
        }

        var name = Spaces().Replace(sb.ToString(), " ").Trim();
        if (name.Length > MaxNameLength)
        {
            name = name[..MaxNameLength].TrimEnd();
        }

        return name.Length == 0 ? null : name;
    }

    /// <summary>
    /// UserName khách do trang tích hợp gửi kèm (D-057) — KHÔNG được kiểm chứng: chỉ để hiển thị, KHÔNG gán vào UserName của
    /// người tham gia (tra cứu theo UserName sẽ nhận nhầm tin của tài khoản thật). Cùng mẫu với UserName pfr-api; sai → null.
    /// </summary>
    public static string? CleanUserName(string? input)
    {
        var value = input?.Trim();
        return string.IsNullOrEmpty(value) || !UserNamePattern().IsMatch(value) ? null : value;
    }

    /// <summary>
    /// Tên hiển thị cho môi giới / hỗ trợ: tên khách nhập, không có thì "Khách 0912 345 678".
    /// Có UserName khách tự khai (D-057) → thêm "(UserName)" phía sau, tổng tối đa <see cref="MaxNameLength"/> ký tự.
    /// </summary>
    public static string DisplayName(string phone, string? name, string? claimedUserName = null)
    {
        var baseName = name ?? $"Khách {phone[..4]} {phone[4..7]} {phone[7..]}";
        if (claimedUserName is null)
        {
            return baseName;
        }

        var suffix = $" ({claimedUserName})";
        var room = MaxNameLength - suffix.Length;
        if (room < 1)
        {
            return baseName;
        }

        return (baseName.Length > room ? baseName[..room].TrimEnd() : baseName) + suffix;
    }

    public static string NewUserId() => UserIdPrefix + Guid.NewGuid().ToString("N");

    [GeneratedRegex(@"[\s.\-()]", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex Separators();

    [GeneratedRegex(@"^0[35789]\d{8}$", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex MobilePhone();

    [GeneratedRegex(@"\s{2,}", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^[A-Za-z0-9_.@+\-]{1,64}$", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex UserNamePattern();
}
