using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace PhongTot.Chat.Service.Moderation;

/// <summary>Quy tắc lọc tự động — cấu hình ở appsettings "Moderation".</summary>
public sealed class ModerationOptions
{
    public const string SectionName = "Moderation";

    /// <summary>Từ khóa giao dịch ngoài nền tảng (so khớp không dấu, không phân biệt hoa thường).</summary>
    public IList<string> OffPlatformKeywords { get; } =
    [
        "chuyen khoan rieng",
        "chuyen khoan truc tiep",
        "chuyen khoan tien coc truc tiep",
        "chuyen tien coc truc tiep",
        "chuyen coc truc tiep",
        "dat coc truc tiep",
        "coc truc tiep",
        "coc ngoai",
        "dat coc ngoai",
        "khong qua app",
        "so tai khoan",
        "stk",
    ];

    public IList<string> AbusiveWords { get; } = ["dm", "dmm", "vcl", "vl", "lua dao", "do ngu", "cho chet"];

    /// <summary>
    /// Quy tắc cụm: tin chứa MỘT cụm "chuyển tiền" VÀ MỘT cụm "ngoài nền tảng" (không cần liền nhau),
    /// vd. "chuyển khoản tiền cọc trực tiếp", "chuyển tiền riêng cho chị". So khớp không dấu.
    /// </summary>
    public IList<string> TransferPhrases { get; } = ["chuyen khoan", "chuyen tien", "ck tien", "gui tien", "nop coc", "dong coc"];

    public IList<string> OffPlatformQualifiers { get; } = ["truc tiep", "rieng", "ngoai app", "khong qua app", "qua tai khoan", "vao tai khoan"];

    /// <summary>Phát hiện số điện thoại Việt Nam trong tin.</summary>
    public bool DetectPhoneNumbers { get; set; } = true;

    /// <summary>Phát hiện chuỗi số dài giống số tài khoản ngân hàng.</summary>
    public bool DetectBankAccounts { get; set; } = true;
}

/// <summary>Kết quả kiểm duyệt: lý do gắn cờ, hoặc null nếu sạch.</summary>
public static class FlagReasons
{
    public const string OffPlatformPayment = "off_platform_payment";
    public const string AbusiveLanguage = "abusive_language";
}

/// <summary>Bộ lọc chạy khi lưu tin. Không chặn gửi — chỉ gắn cờ để admin xem ở "Bị gắn cờ".</summary>
public sealed partial class AutoModerator(IOptions<ModerationOptions> options)
{
    private readonly ModerationOptions _options = options.Value;

    public string? Evaluate(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var normalized = Normalize(content);
        var padded = $" {normalized} ";

        if (_options.AbusiveWords.Any(w => padded.Contains($" {w} ", StringComparison.Ordinal)))
        {
            return FlagReasons.AbusiveLanguage;
        }

        if (_options.OffPlatformKeywords.Any(k => normalized.Contains(k, StringComparison.Ordinal)))
        {
            return FlagReasons.OffPlatformPayment;
        }

        if (_options.TransferPhrases.Any(t => padded.Contains($" {t} ", StringComparison.Ordinal))
            && _options.OffPlatformQualifiers.Any(q => padded.Contains($" {q} ", StringComparison.Ordinal)))
        {
            return FlagReasons.OffPlatformPayment;
        }

        var digitsOnly = DigitGroupSeparator().Replace(content, string.Empty);
        if (_options.DetectPhoneNumbers && PhoneRegex().IsMatch(digitsOnly))
        {
            return FlagReasons.OffPlatformPayment;
        }

        if (_options.DetectBankAccounts && BankAccountRegex().IsMatch(digitsOnly))
        {
            return FlagReasons.OffPlatformPayment;
        }

        return null;
    }

    /// <summary>Chuẩn hoá: chữ thường, bỏ dấu tiếng Việt, gộp khoảng trắng, bỏ dấu câu.</summary>
    public static string Normalize(string input)
    {
        var lower = input.ToLowerInvariant().Replace('đ', 'd');
        var decomposed = lower.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var lastSpace = false;
        foreach (var c in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
                lastSpace = false;
            }
            else if (!lastSpace)
            {
                sb.Append(' ');
                lastSpace = true;
            }
        }

        return sb.ToString().Trim();
    }

    [GeneratedRegex(@"(?<=\d)[\s.\-]+(?=\d)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex DigitGroupSeparator();

    [GeneratedRegex(@"(?<!\d)(?:\+?84|0)(?:3|5|7|8|9)\d{8}(?!\d)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"(?<!\d)\d{9,16}(?!\d)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex BankAccountRegex();
}
