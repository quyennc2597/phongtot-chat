using Hdy.Service.Moderation;

namespace Chat.UnitTests.Application;

public sealed class AutoModeratorTests
{
    private readonly AutoModerator _moderator = new(Microsoft.Extensions.Options.Options.Create(new ModerationOptions()));

    [Theory]
    [InlineData("Anh chuyển khoản riêng cho em nha")]
    [InlineData("anh chuyen khoan rieng cho em nha")]
    [InlineData("CHUYỂN KHOẢN RIÊNG!!!")]
    [InlineData("Đặt cọc ngoài được không chị?")]
    [InlineData("dat coc ngoai duoc ko")]
    [InlineData("Mình giao dịch không qua app cho nhanh")]
    [InlineData("Số tài khoản của chị là gì?")]
    [InlineData("so tai khoan cua chi")]
    [InlineData("STK: Vietcombank")]
    public void Gan_co_giao_dich_ngoai_nen_tang_co_dau_va_khong_dau(string content)
    {
        _moderator.Evaluate(content).Should().Be(FlagReasons.OffPlatformPayment);
    }

    /// <summary>US-038: từ khoá "chuyển khoản tiền cọc trực tiếp" (đúng câu tin bị gắn cờ trong mockup AdminChat).</summary>
    [Theory]
    [InlineData("Vậy em chuyển khoản tiền cọc trực tiếp cho chị nhé")]
    [InlineData("chuyển khoản tiền cọc trực tiếp")]
    public void Gan_co_cau_chuyen_khoan_tien_coc_truc_tiep_US038(string content)
    {
        _moderator.Evaluate(content).Should().Be(FlagReasons.OffPlatformPayment, "US-038 — xem docs/bugs/BUG-001.md");
    }

    [Theory]
    [InlineData("Gọi em 0901234812 nhé")]
    [InlineData("sđt 0901 234 812")]
    [InlineData("zalo 0901.234.812")]
    [InlineData("0901-234-812")]
    [InlineData("+84901234812")]
    [InlineData("84 357 123 456")]
    [InlineData("liên hệ 0375123456")]
    public void Gan_co_so_dien_thoai_Viet_Nam(string content)
    {
        _moderator.Evaluate(content).Should().Be(FlagReasons.OffPlatformPayment);
    }

    [Theory]
    [InlineData("Chị gửi vào 1903 4567 8901 23 Techcombank")]
    [InlineData("0071000123456")]
    [InlineData("TK 123456789")]
    public void Gan_co_so_tai_khoan_ngan_hang(string content)
    {
        _moderator.Evaluate(content).Should().Be(FlagReasons.OffPlatformPayment);
    }

    [Theory]
    [InlineData("Đồ ngu")]
    [InlineData("do ngu")]
    [InlineData("Phòng đẹp vl")]
    [InlineData("đm")]
    public void Gan_co_ngon_tu_xuc_pham(string content)
    {
        _moderator.Evaluate(content).Should().Be(FlagReasons.AbusiveLanguage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Phòng còn trống không anh?")]
    [InlineData("Giá 3.500.000đ/tháng, cọc 1 tháng")]
    [InlineData("Hẹn anh 9h30 ngày 20/11 xem phòng P402")]
    [InlineData("Chiều nay 17h30 em qua")]
    [InlineData("Em là vlogger, xem phòng được không?")]
    [InlineData("Diện tích 25m2, tầng 4")]
    public void Khong_gan_co_tin_sach(string? content)
    {
        _moderator.Evaluate(content).Should().BeNull();
    }

    [Fact]
    public void Tat_phat_hien_so_dien_thoai_va_stk_theo_cau_hinh()
    {
        var moderator = new AutoModerator(Microsoft.Extensions.Options.Options.Create(new ModerationOptions { DetectPhoneNumbers = false, DetectBankAccounts = false }));
        moderator.Evaluate("Gọi em 0901234812").Should().BeNull();
        moderator.Evaluate("1903456789012").Should().BeNull();
    }

    [Theory]
    [InlineData("Đặt   CỌC!!  ngoài", "dat coc ngoai")]
    [InlineData("Phòng Tốt", "phong tot")]
    [InlineData("  ĐƯỜNG  ", "duong")]
    public void Normalize_bo_dau_chu_thuong_gop_khoang_trang(string input, string expected)
    {
        AutoModerator.Normalize(input).Should().Be(expected);
    }
}
