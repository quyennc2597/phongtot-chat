using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Integrations.PhongTot;

/// <summary>
/// Hồ sơ tài khoản từ pfr-api (cache 5 phút).
/// - Có userName → <c>GET /User/GetProfile?userName=</c> (Data: Id, UserName, FullName, Avatar, PhoneNumber, Roles[]).
/// - Không có userName → <c>GET /User/SearchUser?Keyword={userId}</c> và chỉ nhận bản ghi có Id trùng (best effort).
/// - Tìm kiếm (admin "Nhắn tin mới") → <c>GET /User/SearchUser?Keyword=&amp;TypeId=&amp;PageSize=</c>; chỉ lấy bản ghi có Id
///   (chat định danh bằng <c>nameid</c> = Id, KHÔNG dùng UserName làm UserId).
/// Apps suy từ Roles như <c>AppTypes.FromRoles</c> (Customer luôn được).
/// </summary>
public sealed class PfrUserDirectory(PfrApiClient client, IMemoryCache cache, IOptions<PhongTotOptions> options) : IUserDirectory
{
    /// <summary>
    /// RoleType của pfr-api: 1 = Người dùng, 2 = Nhân viên.
    /// TODO(pfr-api): xác nhận môi giới (role Agent) thuộc TypeId nào; tạm coi là Nhân viên.
    /// </summary>
    private static int RoleTypeFor(AppType app) => app == AppType.Broker ? 2 : 1;

    private TimeSpan CacheTtl => TimeSpan.FromMinutes(Math.Max(1, options.Value.CacheMinutes));

    public async Task<UserProfile?> GetProfileAsync(string? userId, string? userName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId) && string.IsNullOrWhiteSpace(userName))
        {
            return null;
        }

        var cacheKey = string.IsNullOrWhiteSpace(userId) ? $"pfr:username:{userName!.ToUpperInvariant()}" : $"pfr:user:{userId}";
        if (cache.TryGetValue(cacheKey, out UserProfile? cached))
        {
            return cached;
        }

        UserProfile? profile = null;
        if (!string.IsNullOrWhiteSpace(userName))
        {
            var data = await client.GetDataAsync($"/User/GetProfile?userName={Uri.EscapeDataString(userName)}", ct);
            if (data is { ValueKind: JsonValueKind.Object } obj)
            {
                // Chỉ có UserName (#18): bắt buộc pfr-api trả Id để làm UserId (nameid).
                profile = PfrJson.GetString(obj, "Id") is null && string.IsNullOrWhiteSpace(userId) ? null : Map(obj, userId ?? string.Empty, null);
            }
        }
        else
        {
            var data = await client.GetDataAsync($"/User/SearchUser?Keyword={Uri.EscapeDataString(userId!)}&PageSize=5", ct);
            profile = Items(data)
                .Where(i => string.Equals(PfrJson.GetString(i, "Id"), userId, StringComparison.Ordinal))
                .Select(i => Map(i, userId!, null))
                .FirstOrDefault();
        }

        if (profile is not null)
        {
            cache.Set(cacheKey, profile, CacheTtl);
        }

        return profile;
    }

    public async Task<IReadOnlyList<UserProfile>> SearchAsync(AppType appType, string keyword, int limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit, 1, 25);
        var cacheKey = string.Create(CultureInfo.InvariantCulture, $"pfr:search:{(byte)appType}:{take}:{keyword.ToUpperInvariant()}");
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<UserProfile>? cached) && cached is not null)
        {
            return cached;
        }

        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"/User/SearchUser?Keyword={Uri.EscapeDataString(keyword)}&TypeId={RoleTypeFor(appType)}&IsActive=true&PageIndex=1&PageSize={take}");
        var data = await client.GetDataAsync(path, ct);
        var result = Items(data)
            .Select(i => (Id: PfrJson.GetString(i, "Id"), Item: i))
            .Where(x => x.Id is not null)
            .Select(x => Map(x.Item, x.Id!, appType))
            .Where(p => p.Apps.Contains(appType))
            .Take(take)
            .ToList();
        cache.Set(cacheKey, (IReadOnlyList<UserProfile>)result, TimeSpan.FromMinutes(1));
        return result;
    }

    private static UserProfile Map(JsonElement obj, string fallbackUserId, AppType? searchedApp)
    {
        var roles = PfrJson.GetStringArray(obj, "Roles");
        IReadOnlyCollection<AppType> apps = [searchedApp ?? AppType.Customer];
        if (roles.Count > 0)
        {
            apps = PhongTotApps.AllowedApps(roles);
        }

        var userName = PfrJson.GetString(obj, "UserName");
        return new UserProfile(
            PfrJson.GetString(obj, "Id") ?? fallbackUserId,
            userName,
            PfrJson.GetString(obj, "FullName", "Name") ?? userName ?? "Người dùng Phòng Tốt",
            PfrJson.GetString(obj, "Avatar", "AvatarUrl"),
            PfrJson.GetString(obj, "PhoneNumber", "Mobile"),
            apps,
            PfrJson.GetString(obj, "Address", "Email"));
    }

    /// <summary>Data có thể là mảng, hoặc object chứa mảng (Items / Data / List / Results).</summary>
    private static List<JsonElement> Items(JsonElement? data)
    {
        if (data is not { } d)
        {
            return [];
        }

        if (d.ValueKind == JsonValueKind.Array)
        {
            return d.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList();
        }

        foreach (var name in new[] { "Items", "Data", "List", "Results", "Users" })
        {
            if (PfrJson.TryGet(d, name, out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                return arr.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList();
            }
        }

        return [];
    }
}
