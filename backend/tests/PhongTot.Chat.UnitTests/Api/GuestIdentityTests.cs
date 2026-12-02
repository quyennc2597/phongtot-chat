using PhongTot.Chat.Api.Auth;

namespace PhongTot.Chat.UnitTests.Api;

/// <summary>ADR-0027: khách nhập số điện thoại để chat — chuẩn hoá số, tên, tên hiển thị, danh tính mới mỗi lần.</summary>
public sealed class GuestIdentityTests
{
    [Theory]
    [InlineData("0912345678", "0912345678")]
    [InlineData("0912 345 678", "0912345678")]
    [InlineData("0912.345.678", "0912345678")]
    [InlineData("091-234-5678", "0912345678")]
    [InlineData("+84912345678", "0912345678")]
    [InlineData("84 912 345 678", "0912345678")]
    [InlineData("(+84) 388 022 821", "0388022821")]
    public void So_hop_le_duoc_chuan_hoa(string input, string expected) =>
        GuestIdentity.NormalizePhone(input).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("091234567")]
    [InlineData("09123456789")]
    [InlineData("0212345678")]
    [InlineData("1912345678")]
    [InlineData("09123abc78")]
    [InlineData("0912345678; DROP TABLE x")]
    public void So_sai_tra_null(string? input) =>
        GuestIdentity.NormalizePhone(input).Should().BeNull();

    [Fact]
    public void Ten_bo_ky_tu_dieu_khien_gop_khoang_trang_cat_60_ky_tu()
    {
        GuestIdentity.CleanName("  Nguyễn \t\n  Văn\u0000 A  ").Should().Be("Nguyễn Văn A");
        GuestIdentity.CleanName("   ").Should().BeNull();
        GuestIdentity.CleanName(new string('a', 100))!.Length.Should().Be(GuestIdentity.MaxNameLength);
    }

    [Fact]
    public void Ten_hien_thi_mac_dinh_la_Khach_kem_so()
    {
        GuestIdentity.DisplayName("0912345678", null).Should().Be("Khách 0912 345 678");
        GuestIdentity.DisplayName("0912345678", "Lan").Should().Be("Lan");
    }

    [Fact]
    public void Moi_lan_nhap_la_danh_tinh_khach_moi_khong_trung_tai_khoan_Phong_Tot()
    {
        var a = GuestIdentity.NewUserId();
        var b = GuestIdentity.NewUserId();

        a.Should().StartWith("guest-").And.NotBe(b);
        a.Length.Should().BeLessThanOrEqualTo(64, "UserId tối đa 64 ký tự (ChatIdentityReader)");
    }
}
