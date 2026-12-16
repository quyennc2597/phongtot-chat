namespace Hdy.Service.Common;

/// <summary>
/// Cấu hình MỘT vai trò người dùng (khách thuê / môi giới / chủ nhà). Ba vai trò dùng chung một luồng chat; khác nhau chỉ ở
/// các cờ / dữ liệu khai báo ở đây — thêm / đổi hành vi theo vai trò → sửa <see cref="RoleProfiles"/>.
/// KHÔNG gồm Admin: khu quản trị là khu riêng, chỉ tài khoản có role trong <c>Auth:AdminRoles</c> vào được (chính sách
/// <c>ChatAdmin</c> trên mọi <c>/api/admin/*</c>), quyền của admin khai báo riêng ở <c>ChatPolicy</c> / các service Admin.
/// </summary>
/// <param name="App">Vai trò.</param>
/// <param name="Key">Tên dùng cho <c>?app=</c> / <c>role=</c> / bridge (customer|broker|host|admin).</param>
/// <param name="Label">Nhãn tiếng Việt.</param>
/// <param name="CanMessage">Vai trò được mở hội thoại 1-1 với (ChatPolicy).</param>
/// <param name="DefaultTarget">Người nhận mặc định khi client chỉ gửi UserName / UserId / SĐT mà không nói vai trò (null = phải nói rõ).</param>
/// <param name="RoomContact">Mở chat từ phòng / tòa nhà mà không chỉ định người nhận → nhắn người phụ trách vai trò này của phòng.</param>
/// <param name="FallbackToSupport">Không nhắn được <see cref="DefaultTarget"/> → chuyển Phòng Tốt Hỗ trợ (ADR-0029), thay vì báo lỗi.</param>
/// <param name="InAppFallback">Trong app mobile (WebView), trước khi chuyển Hỗ trợ: thử người phụ trách vai trò này của phòng (D-051).</param>
/// <param name="CanOpenSupport">Được nhắn hộp thư Phòng Tốt Hỗ trợ.</param>
/// <param name="PageViewPrefix">Tiền tố tin hệ thống "… đang xem: &lt;link&gt;" (null = vai trò này không gửi).</param>
/// <param name="ManagesOwnTemplates">Có "Mẫu tin của tôi".</param>
/// <param name="SeesFullPhone">Thấy số điện thoại đầy đủ của người cùng hội thoại. D-052: tạm TẮT cho mọi vai trò người dùng
/// (sau này mở theo gói trả phí); admin luôn thấy (<see cref="Actor.SeesFullPhone"/>).</param>
/// <param name="HasGreeting">Có lời chào mặc định (admin đặt ở "Mẫu tin" → Lời chào).</param>
public sealed record RoleProfile(
    AppType App,
    string Key,
    string Label,
    IReadOnlySet<AppType> CanMessage,
    AppType? DefaultTarget,
    AppType? RoomContact,
    bool FallbackToSupport,
    AppType? InAppFallback,
    bool CanOpenSupport,
    string? PageViewPrefix,
    bool ManagesOwnTemplates,
    bool SeesFullPhone,
    bool HasGreeting);

/// <summary>Bảng vai trò người dùng — NGUỒN DUY NHẤT cho khác biệt giữa khách thuê / môi giới / chủ nhà (không gồm Admin).</summary>
public static class RoleProfiles
{
    public static readonly RoleProfile Customer = new(
        AppType.Customer,
        "customer",
        "Khách thuê",
        // D-058: khách thuê được nhắn trực tiếp chủ nhà (web, iframe, app) khi chỉ định rõ người nhận (targetAppType=host).
        // Chủ nhà KHÔNG tự mở hội thoại với khách (chỉ trả lời trong hội thoại khách đã mở).
        CanMessage: new HashSet<AppType> { AppType.Broker, AppType.Host },
        DefaultTarget: AppType.Broker,
        RoomContact: AppType.Broker,
        FallbackToSupport: true,
        InAppFallback: AppType.Host,
        CanOpenSupport: true,
        PageViewPrefix: "Khách đang xem: ",
        ManagesOwnTemplates: false,
        SeesFullPhone: false,
        HasGreeting: false);

    public static readonly RoleProfile Broker = new(
        AppType.Broker,
        "broker",
        "Môi giới",
        CanMessage: new HashSet<AppType> { AppType.Customer, AppType.Host },
        DefaultTarget: null,
        RoomContact: AppType.Host,
        FallbackToSupport: false,
        InAppFallback: null,
        CanOpenSupport: true,
        PageViewPrefix: "Môi giới đang xem: ",
        ManagesOwnTemplates: true,
        SeesFullPhone: false,
        HasGreeting: true);

    public static readonly RoleProfile Host = new(
        AppType.Host,
        "host",
        "Chủ nhà",
        CanMessage: new HashSet<AppType> { AppType.Broker },
        DefaultTarget: AppType.Broker,
        RoomContact: AppType.Broker,
        FallbackToSupport: false,
        InAppFallback: null,
        CanOpenSupport: true,
        PageViewPrefix: "Chủ nhà đang xem: ",
        ManagesOwnTemplates: true,
        SeesFullPhone: false,
        HasGreeting: true);

    public static IReadOnlyList<RoleProfile> All { get; } = [Customer, Broker, Host];

    /// <summary>Các vai trò người dùng (khách thuê, môi giới, chủ nhà).</summary>
    public static IReadOnlyList<AppType> EndUserApps { get; } = All.Select(p => p.App).ToArray();

    /// <summary>Cấu hình vai trò người dùng; <c>null</c> với Admin (khu riêng, không cấu hình ở bảng này).</summary>
    public static RoleProfile? Find(AppType app) => app switch
    {
        AppType.Customer => Customer,
        AppType.Broker => Broker,
        AppType.Host => Host,
        _ => null,
    };

    public static bool IsEndUser(AppType? app) => app is { } a && Find(a) is not null;
}
