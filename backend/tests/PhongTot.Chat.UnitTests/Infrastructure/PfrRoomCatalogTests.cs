using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PhongTot.Chat.Service.Integrations.PhongTot;

namespace PhongTot.Chat.UnitTests.Infrastructure;

/// <summary>Map JSON pfr-api (ApartmentDetailModel, Newtonsoft PascalCase) → RoomInfo cho thẻ phòng / cột "Phòng đang trao đổi".</summary>
public sealed class PfrRoomCatalogTests
{
    // Đúng hình dạng ApartmentService.GetApartmentDetail của pfr-api: ReturnResult { IsSuccess, Message, Data { Apartment, Building } }.
    private const string ApartmentDetailJson = """
        {
          "IsSuccess": true,
          "Message": "Lấy dữ liệu thành công",
          "Data": {
            "Apartment": {
              "Id": 10234, "BuildingId": 512, "Name": "P.402", "LeaseStatusId": 1, "FloorNumber": 4, "Acreage": 28.5,
              "Price": 6500000.0, "PromotionPrice": 6200000.0,
              "Medias": [
                { "Id": 2, "ServerPath": "https://img.phongtot.com", "FilePath": "wwwroot/uploads/2026/11/p402-2.jpg", "FileViewPath": "uploads/2026/11/p402-2.jpg", "FileType": "image/jpeg", "DisplayOrder": 2 },
                { "Id": 1, "ServerPath": "https://img.phongtot.com", "FilePath": "wwwroot/uploads/2026/11/p402-1.jpg", "FileViewPath": "uploads/2026/11/p402-1.jpg", "FileType": "image/jpeg", "DisplayOrder": 1 }
              ]
            },
            "Building": { "Id": 512, "Name": "Suha Home Phú Mỹ", "Address": "Ngõ 12 Phú Mỹ", "FullAddress": "Ngõ 12 Phú Mỹ, Mỹ Đình 2, Nam Từ Liêm, Hà Nội" }
          }
        }
        """;

    private sealed class StubHandler(string json, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        public Uri? LastUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        }
    }

    private static (PfrRoomCatalog Catalog, StubHandler Handler) Create(string json, HttpStatusCode status = HttpStatusCode.OK, string mediaBaseUrl = "")
    {
        var handler = new StubHandler(json, status);
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://pfr.test") };
        var client = new PfrApiClient(http, NullLogger<PfrApiClient>.Instance);
        var options = Options.Create(new PhongTotOptions { CacheMinutes = 5, MediaBaseUrl = mediaBaseUrl });
        return (new PfrRoomCatalog(client, new MemoryCache(new MemoryCacheOptions()), options), handler);
    }

    [Fact]
    public async Task Map_day_du_thong_tin_phong_tu_pfr_api()
    {
        var (catalog, handler) = Create(ApartmentDetailJson);

        var room = await catalog.GetRoomAsync("10234", CancellationToken.None);

        handler.LastUri!.PathAndQuery.Should().Be("/Apartment/Detail?id=10234");
        room.Should().NotBeNull();
        room!.Id.Should().Be("10234");
        room.BuildingId.Should().Be("512");
        room.BuildingName.Should().Be("Suha Home Phú Mỹ");
        room.RoomTitle.Should().Be("P.402");
        room.Address.Should().Be("Ngõ 12 Phú Mỹ, Mỹ Đình 2, Nam Từ Liêm, Hà Nội", "ưu tiên FullAddress");
        room.PriceFrom.Should().Be(6_200_000m, "có giá ưu đãi thì hiện giá ưu đãi");
        room.AvailableRooms.Should().Be(1, "LeaseStatusId = 1 (Đang trống)");
        room.ThumbUrl.Should().Be("https://img.phongtot.com/uploads/2026/11/p402-1.jpg", "ảnh DisplayOrder nhỏ nhất, ServerPath + FileViewPath");
        room.Tags.Should().Equal("28.5 m²", "Tầng 4", "Đang trống");
    }

    [Fact]
    public async Task Duong_dan_anh_tuong_doi_ghep_MediaBaseUrl()
    {
        var json = ApartmentDetailJson.Replace("\"ServerPath\": \"https://img.phongtot.com\", ", string.Empty, StringComparison.Ordinal);
        var (catalog, _) = Create(json, mediaBaseUrl: "https://cdn.phongtot.com/media/");

        var room = await catalog.GetRoomAsync("10234", CancellationToken.None);

        room!.ThumbUrl.Should().Be("https://cdn.phongtot.com/media/uploads/2026/11/p402-1.jpg");
    }

    [Fact]
    public async Task Duong_dan_anh_khong_phai_http_bi_bo_qua()
    {
        var json = ApartmentDetailJson.Replace("https://img.phongtot.com", "javascript:alert(1)", StringComparison.Ordinal);
        var (catalog, _) = Create(json);

        var room = await catalog.GetRoomAsync("10234", CancellationToken.None);

        room!.ThumbUrl.Should().BeNull("chỉ chấp nhận http/https");
    }

    [Fact]
    public async Task Cache_5_phut_khong_goi_lai_pfr_api()
    {
        var (catalog, handler) = Create(ApartmentDetailJson);

        await catalog.GetRoomAsync("10234", CancellationToken.None);
        await catalog.GetRoomAsync("10234", CancellationToken.None);

        handler.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Phong_khong_ton_tai_tra_null()
    {
        var (catalog, _) = Create("""{ "IsSuccess": false, "Message": "Không tìm thấy Phòng", "Data": null }""", HttpStatusCode.OK);

        (await catalog.GetRoomAsync("999", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Pfr_api_loi_tra_null_khong_nem_loi()
    {
        var (catalog, _) = Create("""{ "IsSuccess": false }""", HttpStatusCode.BadRequest);

        (await catalog.GetRoomAsync("10234", CancellationToken.None)).Should().BeNull();
    }
}
