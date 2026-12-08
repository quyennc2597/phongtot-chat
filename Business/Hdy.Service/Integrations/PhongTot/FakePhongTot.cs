using Hdy.Service.Abstractions;
using Hdy.Service.Moderation;

namespace Hdy.Service.Integrations.PhongTot;

/// <summary>
/// Dữ liệu giả lập pfr-api cho Development (<c>PhongTot:UseFake=true</c>). Id khớp DevSeeder (Repository/Context/Seed):
/// user "seed-*", phòng "suha-phu-my-p402", tòa nhà "suha-home-phu-my"…, lịch hẹn "seed-apt-p402", phiếu cọc "seed-dep-p402".
/// </summary>
public static class FakePhongTotData
{
    public static readonly IReadOnlyList<UserProfile> Users =
    [
        User("seed-broker-tuan", "tuan.broker", "Nguyễn Minh Tuấn", "0912345678", "Môi giới · Nam Từ Liêm", AppType.Broker),
        User("seed-broker-thuha", "thuha.broker", "Trần Thu Hà", "0987654321", "Môi giới · Thanh Xuân", AppType.Broker),
        User("seed-broker-nam", "nam.broker", "Lê Văn Nam", "0905111222", "Môi giới · Thanh Xuân", AppType.Broker),
        User("seed-quocbao", "quocbao", "Phạm Quốc Bảo", "0861234431", "Môi giới & Chủ nhà · Mỹ Đình", AppType.Broker, AppType.Host),
        User("seed-customer-hoanganh", "hoanganh", "Hoàng Anh", "0977000111", "Khách thuê", AppType.Customer),
        User("seed-customer-ngocmai", "ngocmai", "Ngọc Mai", "0966000222", "Khách thuê", AppType.Customer),
        User("seed-customer-duchuy", "duchuy", "Đức Huy", "0355000333", "Khách thuê", AppType.Customer),
        User("seed-host-lan", "lan.host", "Nguyễn Thị Lan", "0901234812", "Chủ nhà · Suha Home Phú Mỹ", AppType.Host),
        User("seed-host-thanhthu", "thanhthu.host", "Vũ Thanh Thu", "0941234270", "Chủ nhà", AppType.Host),
        User("seed-admin-thuha", "thuha.admin", "Thu Hà", null, "Phòng Tốt Hỗ trợ", AppType.Admin),
    ];

    public static readonly IReadOnlyList<RoomInfo> Buildings =
    [
        new("suha-home-phu-my", "suha-home-phu-my", "Suha Home Phú Mỹ - Nam Từ Liêm", null, "Ngõ 32 Phú Mỹ, Mỹ Đình 2, Nam Từ Liêm, Hà Nội", 3_500_000m, 1, null, "seed-broker-tuan", "seed-host-lan", ["Gần ĐH", "Có thang máy"]) { BrokerUserName = "tuan.broker", HostUserName = "lan.host", PageUrl = "https://phongtot.com/cho-thue-phong-tro-hn/quan-nam-tu-liem/suha-home-phu-my" },
        new("friends-team-quan-nhan", "friends-team-quan-nhan", "Friends Team Quan Nhân - Thanh Xuân", null, "Quan Nhân, Thanh Xuân, Hà Nội", 4_200_000m, 2, null, "seed-broker-thuha", "seed-host-thanhthu", []) { BrokerUserName = "thuha.broker", HostUserName = "thanhthu.host" },
        new("ta-home-tran-dien", "ta-home-tran-dien", "TA Home Trần Điền - Thanh Xuân", null, "Trần Điền, Thanh Xuân, Hà Nội", 3_800_000m, 3, null, "seed-broker-nam", "seed-host-thanhthu", []) { BrokerUserName = "nam.broker", HostUserName = "thanhthu.host" },
        new("bp-home-my-dinh", "bp-home-my-dinh", "BP Home Mỹ Đình - Nam Từ Liêm", null, "Mỹ Đình, Nam Từ Liêm, Hà Nội", 4_000_000m, 1, null, "seed-quocbao", "seed-quocbao", []) { BrokerUserName = "quocbao", HostUserName = "quocbao" },
    ];

    public static readonly IReadOnlyList<RoomInfo> Rooms =
    [
        new("suha-phu-my-p402", "suha-home-phu-my", "Suha Home Phú Mỹ - Nam Từ Liêm", "P.402", "Ngõ 32 Phú Mỹ, Mỹ Đình 2, Nam Từ Liêm, Hà Nội", 3_500_000m, 1, null, "seed-broker-tuan", "seed-host-lan", ["Ban công", "Nuôi mèo nhỏ"]) { BrokerUserName = "tuan.broker", HostUserName = "lan.host", PageUrl = "https://phongtot.com/cho-thue-phong-tro-hn/quan-nam-tu-liem/suha-home-phu-my" },
        // Phòng CHƯA có môi giới (chủ nhà tự quản lý): khách bấm "Nhắn" → Phòng Tốt Hỗ trợ tiếp nhận.
        new("cau-giay-p101", null, "Nhà riêng Cầu Giấy", "P.101", "Dịch Vọng Hậu, Cầu Giấy, Hà Nội", 3_000_000m, 1, null, null, "seed-host-thanhthu", []) { HostUserName = "thanhthu.host", PageUrl = "https://phongtot.com/cho-thue-phong-tro-hn/quan-cau-giay/nha-rieng-cau-giay" },
    ];

    /// <summary>Lịch hẹn giả: 17:30 giờ VN (10:30 UTC) của "hôm nay" theo <see cref="IClock"/> (L-06 — không dùng DateTime.UtcNow).</summary>
    public static IReadOnlyList<AppointmentInfo> Appointments(DateTime utcNow) =>
    [
        new("seed-apt-p402", utcNow.Date.AddHours(10).AddMinutes(30), "Suha Home Phú Mỹ, P.402", "confirmed", "suha-phu-my-p402"),
        new("seed-apt-p402-request", utcNow.Date.AddHours(10).AddMinutes(30), "Suha Home Phú Mỹ, P.402 · 1 khách", "pending", "suha-phu-my-p402"),
    ];

    public static readonly IReadOnlyList<DepositInfo> Deposits =
    [
        new("seed-dep-p402", "P.402", 3_500_000m, "waiting_host", "Hoàng Anh"),
    ];

    private static UserProfile User(string id, string userName, string name, string? phone, string description, params AppType[] apps) =>
        new(id, userName, name, null, phone, apps.Contains(AppType.Customer) ? apps : [AppType.Customer, .. apps], description);
}

/// <summary>IUserDirectory giả lập: danh sách cố định + participant đã có trong DB chat (người tự đăng nhập bằng /dev/token).</summary>
public sealed class FakeUserDirectory(IParticipantRepository participants) : IUserDirectory
{
    private static readonly AppType[] _allApps = [AppType.Customer, AppType.Broker, AppType.Host, AppType.Admin];

    public async Task<UserProfile?> GetProfileAsync(string? userId, string? userName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId) && string.IsNullOrWhiteSpace(userName))
        {
            return null;
        }

        var known = FakePhongTotData.Users.FirstOrDefault(u =>
            string.Equals(u.UserId, userId, StringComparison.Ordinal)
            || (userName is not null && string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase)));
        if (known is not null)
        {
            return known;
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            // Chỉ có UserName mà không có trong danh sách giả lập → coi như không tồn tại (giống pfr-api không trả Id).
            return null;
        }

        var apps = new List<AppType>();
        ChatParticipant? any = null;
        foreach (var app in _allApps)
        {
            var p = await participants.FindByUserAsync(userId, app, ct);
            if (p is not null)
            {
                apps.Add(app);
                any ??= p;
            }
        }

        if (any is null)
        {
            // Dev: tài khoản lạ vẫn hợp lệ với mọi vai trò để thử nghiệm.
            return new UserProfile(userId, userName, userName ?? $"Người dùng {userId}", null, null, _allApps, "Tài khoản thử nghiệm");
        }

        return new UserProfile(userId, any.UserName ?? userName, any.DisplayName, any.AvatarUrl, null, apps.Union([AppType.Customer]).ToList(), null);
    }

    public Task<IReadOnlyList<UserProfile>> SearchAsync(AppType appType, string keyword, int limit, CancellationToken ct)
    {
        var needle = AutoModerator.Normalize(keyword);
        IReadOnlyList<UserProfile> result = FakePhongTotData.Users
            .Where(u => u.Apps.Contains(appType))
            .Where(u => AutoModerator.Normalize(u.DisplayName).Contains(needle, StringComparison.Ordinal)
                || (u.UserName?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                || (u.Phone?.Contains(keyword, StringComparison.Ordinal) ?? false))
            .Take(limit)
            .ToList();
        return Task.FromResult(result);
    }
}

public sealed class FakeRoomCatalog : IRoomCatalog
{
    public Task<RoomInfo?> GetRoomAsync(string roomId, CancellationToken ct) =>
        Task.FromResult(FakePhongTotData.Rooms.FirstOrDefault(r => string.Equals(r.Id, roomId, StringComparison.OrdinalIgnoreCase)));

    public Task<RoomInfo?> GetBuildingAsync(string buildingId, CancellationToken ct) =>
        Task.FromResult(FakePhongTotData.Buildings.FirstOrDefault(b => string.Equals(b.Id, buildingId, StringComparison.OrdinalIgnoreCase)));
}

public sealed class FakeAppointmentGateway(IClock clock) : IAppointmentGateway
{
    public Task<AppointmentInfo?> GetAppointmentAsync(string appointmentId, CancellationToken ct) =>
        Task.FromResult(FakePhongTotData.Appointments(clock.UtcNow).FirstOrDefault(a => string.Equals(a.Id, appointmentId, StringComparison.Ordinal)));
}

public sealed class FakeDepositGateway : IDepositGateway
{
    public Task<DepositInfo?> GetDepositAsync(string depositId, CancellationToken ct) =>
        Task.FromResult(FakePhongTotData.Deposits.FirstOrDefault(d => string.Equals(d.Id, depositId, StringComparison.Ordinal)));
}
