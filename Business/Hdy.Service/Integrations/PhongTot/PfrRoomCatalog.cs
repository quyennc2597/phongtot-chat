using System.Text.Json;
using Hdy.Service.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hdy.Service.Integrations.PhongTot;

/// <summary>
/// Phòng / tòa nhà từ pfr-api, cache 5 phút.
/// - Phòng: <c>GET /Apartment/Detail?id=</c> → Data { Apartment { Id, BuildingId, Name, Price }, Building { Name, Address, UserName, Manager } }.
/// - Tòa nhà: <c>GET /Building/Detail?id=</c> → Data { Id, Name, Address, Price, UserName, Manager }.
/// pfr-api chỉ trả UserName của môi giới (Manager) / chủ nhà (UserName) → điền BrokerUserName/HostUserName (quyết định #18).
/// LƯU Ý: <c>/Building/Detail</c> của pfr-api GHI lượt xem (SaveViewAsync, TrackAreaAsync) mỗi lần gọi → cache bắt buộc;
/// nên xin pfr-api thêm endpoint đọc thuần cho service-to-service.
/// </summary>
public sealed class PfrRoomCatalog(PfrApiClient client, IMemoryCache cache, IOptions<PhongTotOptions> options) : IRoomCatalog
{
    /// <summary>pfr-api lưu FilePath dạng "wwwroot/..." (SavedMediaModel.FileViewPath bỏ tiền tố này).</summary>
    private const string WwwRootPrefix = "wwwroot/";

    private TimeSpan CacheTtl => TimeSpan.FromMinutes(Math.Max(1, options.Value.CacheMinutes));

    public Task<RoomInfo?> GetRoomAsync(string roomId, CancellationToken ct) =>
        GetCachedAsync($"pfr:room:{roomId}", $"/Apartment/Detail?id={Uri.EscapeDataString(roomId)}", data => MapRoom(roomId, data), ct,
            (info, token) => WithHostAsync(roomId, info, token));

    public Task<RoomInfo?> GetBuildingAsync(string buildingId, CancellationToken ct) =>
        GetCachedAsync($"pfr:building:{buildingId}", $"/Building/Detail?id={Uri.EscapeDataString(buildingId)}", data => MapBuilding(buildingId, data), ct);

    private async Task<RoomInfo?> GetCachedAsync(
        string cacheKey,
        string path,
        Func<JsonElement, RoomInfo?> map,
        CancellationToken ct,
        Func<RoomInfo, CancellationToken, Task<(RoomInfo Info, bool Complete)>>? enrich = null)
    {
        if (cache.TryGetValue(cacheKey, out RoomInfo? cached))
        {
            return cached;
        }

        var data = await client.GetDataAsync(path, ct);
        var info = data is { ValueKind: JsonValueKind.Object } obj ? map(obj) : null;
        if (info is null)
        {
            return null;
        }

        var complete = true;
        if (enrich is not null)
        {
            (info, complete) = await enrich(info, ct);
        }

        // Tra bổ sung lỗi tạm thời → không cache, lần sau tra lại (tránh 5 phút liền khách bị chuyển Hỗ trợ).
        if (complete)
        {
            cache.Set(cacheKey, info, CacheTtl);
        }

        return info;
    }

    /// <summary>
    /// /Apartment/Detail không trả chủ nhà → hỏi endpoint nội bộ <see cref="PhongTotOptions.RoomContactPath"/> (chỉ trả UserName chủ nhà).
    /// Không có <see cref="PhongTotOptions.InternalKey"/> hoặc roomId không phải số → giữ nguyên.
    /// </summary>
    private async Task<(RoomInfo Info, bool Complete)> WithHostAsync(string roomId, RoomInfo info, CancellationToken ct)
    {
        var o = options.Value;
        if (info.HostUserName is not null || string.IsNullOrWhiteSpace(o.InternalKey) || string.IsNullOrWhiteSpace(o.RoomContactPath)
            || !int.TryParse(roomId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id) || id <= 0)
        {
            return (info, true);
        }

        var path = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{o.RoomContactPath}?roomId={id}");
        var data = await client.GetDataAsync(path, ct, o.InternalKey);
        if (data is not { ValueKind: JsonValueKind.Object } contact)
        {
            return (info, false);
        }

        var host = PfrJson.GetString(contact, "HostUserName");
        return (host is null ? info : info with { HostUserName = host }, true);
    }

    /// <summary>
    /// Map <c>ApartmentDetailModel</c> của pfr-api (Newtonsoft, PascalCase):
    /// Apartment { Id, BuildingId, Name, Price, PromotionPrice, Acreage, FloorNumber, LeaseStatusId, Medias[{ ServerPath, FilePath, FileViewPath, DisplayOrder }] },
    /// Building { Id, Name, Address, FullAddress }. Building.UserName/Manager hiện đã bị comment ở pfr-api → null.
    /// </summary>
    private RoomInfo? MapRoom(string roomId, JsonElement data)
    {
        var apartment = PfrJson.GetObject(data, "Apartment") ?? data;
        var building = PfrJson.GetObject(data, "Building");
        var buildingName = building is { } b ? PfrJson.GetString(b, "Name", "Title") : null;
        if (buildingName is null)
        {
            return null;
        }

        var promotion = PfrJson.GetDecimal(apartment, "PromotionPrice");
        var leaseStatus = PfrJson.GetInt(apartment, "LeaseStatusId");
        // LeaseStatus pfr-api: 1 Đang trống, 2 Đang cọc, 3 Đang ở, 4 Sắp trống.
        int? available = leaseStatus switch
        {
            null => null,
            1 or 4 => 1,
            _ => 0,
        };
        return new RoomInfo(
            PfrJson.GetString(apartment, "Id") ?? roomId,
            PfrJson.GetString(apartment, "BuildingId") ?? PfrJson.GetString(building!.Value, "Id"),
            buildingName,
            PfrJson.GetString(apartment, "Name", "FullName", "Code"),
            PfrJson.GetString(building!.Value, "FullAddress", "Address"),
            promotion is > 0 ? promotion : PfrJson.GetDecimal(apartment, "Price"),
            available,
            FirstMediaUrl(apartment) ?? PfrJson.GetString(apartment, "Avatar", "Thumbnail", "Image") ?? FirstMediaUrl(building!.Value),
            null,
            null,
            RoomTags(apartment, leaseStatus))
        {
            // #18: pfr-api chỉ trả UserName → ParticipantResolver tra UserId qua GetProfile?userName=.
            BrokerUserName = PfrJson.GetString(building!.Value, "Manager"),
            HostUserName = PfrJson.GetString(building!.Value, "UserName"),
            PageUrl = PhongTotPageUrl.From(options.Value.WebBaseUrl, PfrJson.GetString(building!.Value, "Url") ?? PfrJson.GetString(apartment, "Url")),
        };
    }

    private static List<string> RoomTags(JsonElement apartment, int? leaseStatus)
    {
        var tags = new List<string>();
        if (PfrJson.GetDecimal(apartment, "Acreage") is > 0 and var acreage)
        {
            tags.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{acreage:0.#} m²"));
        }

        if (PfrJson.GetInt(apartment, "FloorNumber") is > 0 and var floor)
        {
            tags.Add($"Tầng {floor}");
        }

        var status = leaseStatus switch
        {
            1 => "Đang trống",
            2 => "Đang cọc",
            3 => "Đang có người ở",
            4 => "Sắp trống",
            _ => null,
        };
        if (status is not null)
        {
            tags.Add(status);
        }

        return tags;
    }

    /// <summary>Ảnh đầu tiên (DisplayOrder nhỏ nhất) trong Medias: ServerPath + FileViewPath; đường dẫn tương đối → ghép PhongTot:MediaBaseUrl.</summary>
    private string? FirstMediaUrl(JsonElement owner)
    {
        if (!PfrJson.TryGet(owner, "Medias", out var medias) || medias.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var first = medias.EnumerateArray()
            .Where(m => m.ValueKind == JsonValueKind.Object)
            .Where(m => !(PfrJson.GetString(m, "FileType") is { } t) || !t.Contains("video", StringComparison.OrdinalIgnoreCase))
            .OrderBy(m => PfrJson.GetInt(m, "DisplayOrder") ?? int.MaxValue)
            .FirstOrDefault();
        if (first.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var path = PfrJson.GetString(first, "FileViewPath")
            ?? PfrJson.GetString(first, "FilePath")?.Replace(WwwRootPrefix, string.Empty, StringComparison.OrdinalIgnoreCase);
        if (path is null)
        {
            return null;
        }

        if (Uri.TryCreate(path, UriKind.Absolute, out var abs) && abs.Scheme is "http" or "https")
        {
            return abs.ToString();
        }

        var server = PfrJson.GetString(first, "ServerPath") ?? options.Value.MediaBaseUrl;
        if (string.IsNullOrWhiteSpace(server) || !Uri.TryCreate(server.TrimEnd('/'), UriKind.Absolute, out var baseUri) || baseUri.Scheme is not ("http" or "https"))
        {
            return null;
        }

        // UriBuilder ghép path (tránh tự nối dấu "/"): giữ phần path của server (vd. /uploads) + path ảnh.
        var builder = new UriBuilder(baseUri) { Path = string.Join('/', baseUri.AbsolutePath.Trim('/'), path.TrimStart('/')).TrimStart('/') };
        return builder.Uri.ToString();
    }

    private RoomInfo? MapBuilding(string buildingId, JsonElement data)
    {
        var name = PfrJson.GetString(data, "Name", "Title");
        if (name is null)
        {
            return null;
        }

        return new RoomInfo(
            PfrJson.GetString(data, "Id") ?? buildingId,
            PfrJson.GetString(data, "Id") ?? buildingId,
            name,
            null,
            PfrJson.GetString(data, "FullAddress", "Address"),
            PfrJson.GetDecimal(data, "Price"),
            PfrJson.GetInt(data, "AvailableRooms", "VacantCount"),
            FirstMediaUrl(data) ?? PfrJson.GetString(data, "Avatar", "Thumbnail", "Image"),
            null,
            null,
            [])
        {
            BrokerUserName = PfrJson.GetString(data, "Manager"),
            HostUserName = PfrJson.GetString(data, "UserName"),
            PageUrl = PhongTotPageUrl.From(options.Value.WebBaseUrl, PfrJson.GetString(data, "Url")),
        };
    }
}

/// <summary>Lịch hẹn: pfr-api CHƯA có API. TODO(pfr-api): thay bằng endpoint thật khi có (vd. /Appointment/Detail?id=).</summary>
public sealed partial class PfrAppointmentGateway(ILogger<PfrAppointmentGateway> logger) : IAppointmentGateway
{
    public Task<AppointmentInfo?> GetAppointmentAsync(string appointmentId, CancellationToken ct)
    {
        LogNotAvailable(logger);
        return Task.FromResult<AppointmentInfo?>(null);
    }

    [LoggerMessage(EventId = 7101, Level = LogLevel.Information, Message = "pfr-api chưa có API lịch hẹn: thẻ lịch hẹn bị từ chối")]
    private static partial void LogNotAvailable(ILogger logger);
}

/// <summary>Phiếu cọc: pfr-api CHƯA có API. TODO(pfr-api): thay bằng endpoint thật khi có (vd. /Deposit/Detail?id=).</summary>
public sealed partial class PfrDepositGateway(ILogger<PfrDepositGateway> logger) : IDepositGateway
{
    public Task<DepositInfo?> GetDepositAsync(string depositId, CancellationToken ct)
    {
        LogNotAvailable(logger);
        return Task.FromResult<DepositInfo?>(null);
    }

    [LoggerMessage(EventId = 7102, Level = LogLevel.Information, Message = "pfr-api chưa có API phiếu cọc: thẻ phiếu cọc bị từ chối")]
    private static partial void LogNotAvailable(ILogger logger);
}
