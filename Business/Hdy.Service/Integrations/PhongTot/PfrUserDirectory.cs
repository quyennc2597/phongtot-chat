using System.Globalization;
using System.Text.Json;
using Hdy.Service.Abstractions;
using Hdy.Service.Common;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Hdy.Service.Integrations.PhongTot;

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
        if (!string.IsNullOrWhiteSpace(userName) && await GetInternalProfileAsync(userName, ct) is { } viaKey)
        {
            profile = viaKey;
        }
        else if (!string.IsNullOrWhiteSpace(userName))
        {
            var data = await client.GetDataAsync($"/User/GetProfile?userName={Uri.EscapeDataString(userName)}", ct);
            // Chỉ nhận đúng tài khoản được hỏi: có API (vd. api.phongtot.com) bỏ qua userName và trả hồ sơ của CHÍNH người gọi.
            // pfr-api (pfr.phongtot.com) hiện KHÔNG trả Id trong GetProfile → UserId để rỗng, ParticipantResolver dùng UserName.
            if (data is { ValueKind: JsonValueKind.Object } obj
                && string.Equals(PfrJson.GetString(obj, "UserName"), userName.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                profile = Map(obj, userId ?? string.Empty, null);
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

    /// <summary>
    /// D-060: tra hồ sơ + Roles qua endpoint nội bộ pfr-api (<see cref="PhongTotOptions.UserProfilePath"/>, header <c>X-Internal-Key</c>) —
    /// không phụ thuộc token người đang chat (token chat tự cấp khi đăng nhập web / khách vãng lai pfr-api không nhận).
    /// Chưa cấu hình <see cref="PhongTotOptions.InternalKey"/>, endpoint chưa có (404) hoặc lỗi → null: dùng <c>/User/GetProfile</c> như cũ.
    /// </summary>
    private async Task<UserProfile?> GetInternalProfileAsync(string userName, CancellationToken ct)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.InternalKey) || string.IsNullOrWhiteSpace(o.UserProfilePath))
        {
            return null;
        }

        var data = await client.GetDataAsync($"{o.UserProfilePath}?userName={Uri.EscapeDataString(userName.Trim())}", ct, o.InternalKey);
        if (data is not { ValueKind: JsonValueKind.Object } obj
            || !string.Equals(PfrJson.GetString(obj, "UserName"), userName.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Tài khoản bị khoá trên pfr-api → coi như không có vai trò nào ngoài khách (không mở chat với vai trò chủ nhà / môi giới).
        if (PfrJson.TryGet(obj, "IsActive", out var active) && active.ValueKind == JsonValueKind.False)
        {
            var locked = Map(obj, string.Empty, null);
            return locked with { Apps = [AppType.Customer] };
        }

        return Map(obj, string.Empty, null);
    }

    public async Task<IReadOnlyList<UserProfile>> SearchAsync(AppType appType, string keyword, int limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit, 1, 25);
        var cacheKey = string.Create(CultureInfo.InvariantCulture, $"pfr:search:{(byte)appType}:{take}:{keyword.ToUpperInvariant()}");
        // Gọi bằng token người dùng (không có ServiceToken): pfr-api lọc SearchUser theo quyền người gọi → không dùng chung cache.
        var shared = !string.IsNullOrWhiteSpace(options.Value.ServiceToken);
        if (shared && cache.TryGetValue(cacheKey, out IReadOnlyList<UserProfile>? cached) && cached is not null)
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
        if (shared)
        {
            cache.Set(cacheKey, (IReadOnlyList<UserProfile>)result, TimeSpan.FromMinutes(1));
        }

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
