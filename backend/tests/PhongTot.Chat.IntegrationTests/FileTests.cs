using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using PhongTot.Chat.IntegrationTests.Infrastructure;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Service.Abstractions;

namespace PhongTot.Chat.IntegrationTests;

/// <summary>US-063 (IT7) upload sai định dạng / quá cỡ; US-064 (IT8) người ngoài không tải được file; US-033/034.</summary>
[Collection(ApiCollection.Name)]
public sealed partial class FileTests(ChatApiFactory factory)
{
    private const long MaxImageBytes = 10L * 1024 * 1024;

    private static readonly byte[] _pngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52];

    private static byte[] Png(int size = 256)
    {
        var bytes = new byte[size];
        _pngHeader.CopyTo(bytes, 0);
        for (var i = _pngHeader.Length; i < size; i++)
        {
            bytes[i] = (byte)(i % 251);
        }

        return bytes;
    }

    private static async Task<HttpResponseMessage> UploadAsync(ChatUser user, Guid conversationId, byte[] content, string fileName)
    {
        // Thứ tự phần: trường → file CUỐI (endpoint stream thủ công).
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(conversationId.ToString()), "conversationId");
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg"); // client nói dối Content-Type
        form.Add(file, "file", fileName);
        return await user.Http.PostAsync(new Uri("/api/files", UriKind.Relative), form);
    }

    private int FilesOnDisk(Guid conversationId)
    {
        if (!Directory.Exists(factory.StorageRoot))
        {
            return 0;
        }

        return Directory.EnumerateFiles(factory.StorageRoot, "*", SearchOption.AllDirectories)
            .Count(f => f.Contains(conversationId.ToString("N"), StringComparison.OrdinalIgnoreCase));
    }

    private Task<long> AttachmentsAsync(Guid conversationId) =>
        factory.ScalarAsync("SELECT COUNT(*) FROM chat.Attachments WHERE ConversationId = @c", ("@c", conversationId));

    private async Task<(ChatUser A, ChatUser B, Guid Conv)> PairAsync()
    {
        var a = await ChatUser.CreateAsync(factory, AppType.Customer);
        var b = await ChatUser.CreateAsync(factory, AppType.Broker);
        return (a, b, await a.OpenConversationWithAsync(b));
    }

    // ---------- IT7 / US-063 ----------
    [Fact]
    public async Task IT7_exe_doi_duoi_jpg_bi_tu_choi_khong_luu_file_khong_tao_Attachment()
    {
        var (a, b, conv) = await PairAsync();
        using (a)
        using (b)
        {
            var exe = new byte[4096];
            "MZ"u8.CopyTo(exe);
            exe[0x3C] = 0x80;

            var response = await UploadAsync(a, conv, exe, "anh-phong.jpg");

            response.IsSuccessStatusCode.Should().BeFalse();
            ((int)response.StatusCode).Should().BeInRange(400, 499);
            (await response.ProblemCodeAsync()).Should().Be("unsupported_file_type");
            FilesOnDisk(conv).Should().Be(0);
            (await AttachmentsAsync(conv)).Should().Be(0);
        }
    }

    [Fact]
    public async Task IT7_anh_10MB_cong_1_byte_bi_tu_choi_xoa_file_do_khong_tao_Attachment()
    {
        var (a, b, conv) = await PairAsync();
        using (a)
        using (b)
        {
            var response = await UploadAsync(a, conv, Png((int)MaxImageBytes + 1), "lon.png");

            response.IsSuccessStatusCode.Should().BeFalse();
            ((int)response.StatusCode).Should().BeInRange(400, 499);
            (await response.ProblemCodeAsync()).Should().Be("file_too_large");
            FilesOnDisk(conv).Should().Be(0, "file dở dang phải bị xoá");
            (await AttachmentsAsync(conv)).Should().Be(0);
        }
    }

    [Fact]
    public async Task IT7_anh_dung_10MB_duoc_nhan()
    {
        var (a, b, conv) = await PairAsync();
        using (a)
        using (b)
        {
            var result = await (await UploadAsync(a, conv, Png((int)MaxImageBytes), "vua.png")).JsonAsync();
            result["contentType"]!.GetValue<string>().Should().Be("image/png", "định dạng lấy từ magic bytes, không tin Content-Type client");
            result["sizeBytes"]!.GetValue<long>().Should().Be(MaxImageBytes);
            FilesOnDisk(conv).Should().Be(1);
        }
    }

    /// <summary>US-063 + quyết định #24 (BUG-005): sai định dạng → 415, quá cỡ → 413.</summary>
    [Fact]
    public async Task IT7_ma_HTTP_theo_US063_415_va_413()
    {
        var (a, b, conv) = await PairAsync();
        using (a)
        using (b)
        {
            var exe = new byte[1024];
            "MZ"u8.CopyTo(exe);
            var wrongType = await UploadAsync(a, conv, exe, "virus.jpg");
            var tooLarge = await UploadAsync(a, conv, Png((int)MaxImageBytes + 1), "lon.png");

            wrongType.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType, "US-063, quyết định #24");
            tooLarge.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge, "US-063, quyết định #24");
        }
    }

    [Fact]
    public async Task IT7_nguoi_ngoai_khong_upload_duoc_vao_hoi_thoai()
    {
        var (a, b, conv) = await PairAsync();
        using (a)
        using (b)
        using (var c = await ChatUser.CreateAsync(factory, AppType.Broker))
        {
            var response = await UploadAsync(c, conv, Png(), "x.png");
            response.IsSuccessStatusCode.Should().BeFalse();
            FilesOnDisk(conv).Should().Be(0);
        }
    }

    // ---------- IT8 / US-064 ----------
    [Fact]
    public async Task IT8_nguoi_ngoai_khong_tai_duoc_file_thanh_vien_tai_duoc_va_ho_tro_Range()
    {
        var (a, b, conv) = await PairAsync();
        using (a)
        using (b)
        using (var c = await ChatUser.CreateAsync(factory, AppType.Broker))
        using (var anonymous = factory.CreateClient())
        {
            var upload = await (await UploadAsync(a, conv, Png(1024), "hop-dong.png")).JsonAsync();
            var attachmentId = upload["attachmentId"]!.GetValue<long>();
            var url = upload["url"]!.GetValue<string>();

            // C không lấy được URL tải.
            var cDownload = await c.Http.GetAsync(new Uri($"/api/files/{attachmentId}/download-url", UriKind.Relative));
            cDownload.IsSuccessStatusCode.Should().BeFalse();

            // C dùng URL đã ký cho A nhưng đổi p thành C → 403.
            var forged = ParticipantParam().Replace(url, $"p={c.ParticipantId}");
            var cGet = await anonymous.GetAsync(new Uri(forged, UriKind.Relative));
            cGet.StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // B là thành viên nhưng dùng chữ ký của A với p=B → 403 (chữ ký gắn participant).
            var asB = ParticipantParam().Replace(url, $"p={b.ParticipantId}");
            (await anonymous.GetAsync(new Uri(asB, UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // A tải được: 200 và Range → 206.
            var ok = await anonymous.GetAsync(new Uri(url, UriKind.Relative));
            ok.StatusCode.Should().Be(HttpStatusCode.OK);
            (await ok.Content.ReadAsByteArrayAsync()).Should().Equal(Png(1024));

            using var ranged = new HttpRequestMessage(HttpMethod.Get, url);
            ranged.Headers.Range = new RangeHeaderValue(0, 7);
            var partial = await anonymous.SendAsync(ranged);
            partial.StatusCode.Should().Be(HttpStatusCode.PartialContent);
            (await partial.Content.ReadAsByteArrayAsync()).Should().Equal(_pngHeader[..8]);

            // B (thành viên) lấy URL tải của chính mình → tải được, có Content-Disposition.
            var bDownload = await (await b.Http.GetAsync(new Uri($"/api/files/{attachmentId}/download-url", UriKind.Relative))).JsonAsync();
            var dl = await anonymous.GetAsync(new Uri(bDownload["url"]!.GetValue<string>(), UriKind.Relative));
            dl.StatusCode.Should().Be(HttpStatusCode.OK);
            dl.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        }
    }

    [Fact]
    public async Task IT8_chu_ky_hop_le_cua_nguoi_ngoai_van_bi_chan_boi_kiem_tra_thanh_vien()
    {
        var (a, b, conv) = await PairAsync();
        using (a)
        using (b)
        using (var c = await ChatUser.CreateAsync(factory, AppType.Broker))
        using (var anonymous = factory.CreateClient())
        {
            var upload = await (await UploadAsync(a, conv, Png(), "x.png")).JsonAsync();
            var key = upload["key"]!.GetValue<string>();

            // Giả sử C có được chữ ký hợp lệ cho chính mình (vd. lộ khóa / lỗi ký): server vẫn kiểm tra C là thành viên.
            var cSigned = await factory.WithServiceAsync<IFileUrlSigner, string>(s => Task.FromResult(s.CreateSignedUrl(key, c.ParticipantId, download: false)));
            var response = await anonymous.GetAsync(new Uri(cSigned, UriKind.Relative));

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await response.ProblemCodeAsync()).Should().Be("not_member");

            // POST /api/files/sign của C không trả chữ ký cho key của hội thoại khác.
            var signed = await (await c.Http.PostAsync(
                new Uri("/api/files/sign", UriKind.Relative),
                System.Net.Http.Json.JsonContent.Create(new { keys = new[] { key } }))).JsonAsync();
            signed.AsObject().Should().BeEmpty();
        }
    }

    /// <summary>Quyết định #24: người ngoài gọi download-url → 404 (không lộ sự tồn tại của file).</summary>
    [Fact]
    public async Task IT8_download_url_cua_nguoi_ngoai_tra_404()
    {
        var (a, b, conv) = await PairAsync();
        using (a)
        using (b)
        using (var c = await ChatUser.CreateAsync(factory, AppType.Broker))
        {
            var upload = await (await UploadAsync(a, conv, Png(), "x.png")).JsonAsync();
            var response = await c.Http.GetAsync(new Uri($"/api/files/{upload["attachmentId"]}/download-url", UriKind.Relative));
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, "quyết định #24");
        }
    }

    [Fact]
    public async Task IT8_chu_ky_het_han_hoac_sua_dl_bi_403()
    {
        var (a, b, conv) = await PairAsync();
        using (a)
        using (b)
        using (var anonymous = factory.CreateClient())
        {
            var url = (await (await UploadAsync(a, conv, Png(), "x.png")).JsonAsync())["url"]!.GetValue<string>();

            (await anonymous.GetAsync(new Uri(url + "&dl=1", UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            var expired = ExpParam().Replace(url, "exp=1700000000");
            (await anonymous.GetAsync(new Uri(expired, UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await anonymous.GetAsync(new Uri("/files/chat/../appsettings.json?p=1&exp=9999999999&sig=x", UriKind.Relative))).IsSuccessStatusCode.Should().BeFalse();
        }
    }

    [GeneratedRegex(@"(?<=[?&])p=\d+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ParticipantParam();

    [GeneratedRegex(@"(?<=[?&])exp=\d+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ExpParam();
}
