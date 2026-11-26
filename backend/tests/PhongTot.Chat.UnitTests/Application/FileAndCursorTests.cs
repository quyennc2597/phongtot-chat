using System.Text;
using PhongTot.Chat.Repository.Models;
using PhongTot.Chat.Service.Conversations;
using PhongTot.Chat.Service.Files;
using FileOptions = PhongTot.Chat.Service.Files.FileOptions;

namespace PhongTot.Chat.UnitTests.Application;

public sealed class FileSignatureTests
{
    public static TheoryData<byte[], string, string, FileKind> Allowed => new()
    {
        { [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F'], "jpg", "image/jpeg", FileKind.Image },
        { [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D], "png", "image/png", FileKind.Image },
        { Ascii("RIFF\x24\0\0\0WEBPVP8 "), "webp", "image/webp", FileKind.Image },
        { Ascii("%PDF-1.7\n%"), "pdf", "application/pdf", FileKind.Document },
        { Ascii("\0\0\0\x18" + "ftypheic\0\0\0\0"), "heic", "image/heic", FileKind.Image },
        { Ascii("\0\0\0\x18" + "ftypmif1\0\0\0\0"), "heic", "image/heic", FileKind.Image },
        { Ascii("\0\0\0\x14" + "ftypqt  \0\0\0\0"), "mov", "video/quicktime", FileKind.Video },
        { Ascii("\0\0\0\x20" + "ftypisom\0\0\x02\0"), "mp4", "video/mp4", FileKind.Video },
        { Ascii("\0\0\0\x20" + "ftypmp42\0\0\0\0"), "mp4", "video/mp4", FileKind.Video },
    };

    public static TheoryData<byte[]> Rejected => new()
    {
        Ascii("MZ\x90\0\x03\0\0\0\x04\0\0\0"),          // .exe (PE) đổi đuôi .jpg
        Ascii("\x7F" + "ELF\x02\x01\x01\0\0\0\0\0"),     // ELF
        Ascii("PK\x03\x04\x14\0\x06\0\x08\0\0\0"),      // zip / docx / apk
        Ascii("GIF89a\x01\0\x01\0\0\0"),                // gif: không có trong danh sách cho phép
        Ascii("<svg xmlns=\"ht"),                       // svg (XSS)
        Ascii("<!DOCTYPE html>"),                       // html
        Ascii("RIFF\x24\0\0\0WAVEfmt "),                // wav: RIFF nhưng không phải WEBP
        new byte[] { 0xFF, 0xD8 },                                  // jpg cụt
        Array.Empty<byte>(),
    };

    [Theory]
    [MemberData(nameof(Allowed))]
    public void Detect_nhan_dang_dinh_dang_cho_phep_bang_magic_bytes(byte[] header, string ext, string contentType, FileKind kind)
    {
        var detected = FileSignature.Detect(header);
        detected.Should().NotBeNull();
        detected!.Extension.Should().Be(ext);
        detected.ContentType.Should().Be(contentType);
        detected.Kind.Should().Be(kind);
    }

    [Theory]
    [MemberData(nameof(Rejected))]
    public void Detect_tu_choi_dinh_dang_khac(byte[] header)
    {
        FileSignature.Detect(header).Should().BeNull();
    }

    [Fact]
    public void FileOptions_gioi_han_theo_loai()
    {
        var o = new FileOptions();
        o.MaxFor(FileKind.Image).Should().Be(10L * 1024 * 1024);
        o.MaxFor(FileKind.Document).Should().Be(20L * 1024 * 1024);
        o.MaxFor(FileKind.Video).Should().Be(100L * 1024 * 1024);
    }

    [Fact]
    public async Task PrefixedReadStream_tra_lai_header_roi_phan_con_lai()
    {
        var header = new byte[] { 1, 2, 3, 0, 0 };
        using var rest = new MemoryStream([4, 5, 6]);
        await using var stream = new PrefixedReadStream(header, 3, rest);
        using var all = new MemoryStream();
        await stream.CopyToAsync(all);
        all.ToArray().Should().Equal(1, 2, 3, 4, 5, 6);
    }

    private static byte[] Ascii(string s) => s.Select(c => (byte)c).ToArray();
}

public sealed class ConversationCursorTests
{
    [Fact]
    public void Encode_TryDecode_khu_hoi()
    {
        var at = new DateTime(2026, 11, 19, 1, 2, 3, 456, DateTimeKind.Utc);
        var id = Guid.NewGuid();
        var cursor = ConversationCursor.Encode(new ConversationListItemDto { Id = id, LastMessageAt = at });

        ConversationCursor.TryDecode(cursor, out var decodedAt, out var decodedId).Should().BeTrue();
        decodedAt.Should().Be(at);
        decodedAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
        decodedId.Should().Be(id);
    }

    [Fact]
    public void Encode_khong_co_LastMessageAt_thi_null()
    {
        ConversationCursor.Encode(new ConversationListItemDto { Id = Guid.NewGuid() }).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void TryDecode_rong_la_trang_dau(string? cursor)
    {
        ConversationCursor.TryDecode(cursor, out var at, out var id).Should().BeTrue();
        at.Should().BeNull();
        id.Should().BeNull();
    }

    [Theory]
    [InlineData("không-phải-base64!!")]
    [InlineData("abc")]
    public void TryDecode_chuoi_hong_thi_false(string cursor)
    {
        ConversationCursor.TryDecode(cursor, out _, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("0|0f8fad5bd9cb469fa16570867728950e")]
    [InlineData("-5|0f8fad5bd9cb469fa16570867728950e")]
    [InlineData("638000000000000000|not-a-guid")]
    [InlineData("638000000000000000|0f8fad5b-d9cb-469f-a165-70867728950e")]
    [InlineData("638000000000000000")]
    [InlineData("1|2|3")]
    [InlineData("99999999999999999999|0f8fad5bd9cb469fa16570867728950e")]
    public void TryDecode_noi_dung_sai_thi_false(string raw)
    {
        var cursor = Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
        ConversationCursor.TryDecode(cursor, out _, out _).Should().BeFalse();
    }
}
