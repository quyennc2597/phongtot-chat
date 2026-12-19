using Hdy.Service.Common;

namespace Hdy.Service.Abstractions;

/// <summary>Đồng hồ hệ thống (UTC). Không gọi DateTime.UtcNow trực tiếp trong nghiệp vụ.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}

/// <summary>Lấy Actor của request hiện tại (Api cài đặt từ JWT + ChatParticipants).</summary>
public interface ICurrentUser
{
    Task<Actor> GetActorAsync(CancellationToken ct);
}


/// <summary>Ký / kiểm tra URL tải file (HMAC, hạn 15 phút).</summary>
public interface IFileUrlSigner
{
    /// <summary>URL /files/{key}?p=&amp;exp=&amp;sig=&amp;dl= — chữ ký gắn với participant người xem.</summary>
    string CreateSignedUrl(string key, long participantId, bool download, TimeSpan? lifetime = null);

    bool Validate(string key, long participantId, long exp, string sig, bool download);
}

/// <summary>Gửi push FCM.</summary>
public interface IPushSender
{
    /// <summary>Trả về danh sách token không còn hợp lệ để xoá.</summary>
    Task<IReadOnlyList<string>> SendAsync(IReadOnlyCollection<string> tokens, PushMessage message, CancellationToken ct);
}

/// <param name="Title">Tiêu đề thông báo.</param>
/// <param name="Body">Nội dung thông báo.</param>
/// <param name="Data">Dữ liệu điều hướng cho app.</param>
/// <param name="Badge">
/// Tổng tin chưa đọc của người nhận (0–99): iOS <c>aps.badge</c>, Android <c>notification_count</c>. null = không đổi badge.
/// </param>
public sealed record PushMessage(string Title, string Body, IReadOnlyDictionary<string, string> Data, int? Badge = null);

/// <summary>
/// Gửi push theo tài khoản (UserName) thay vì token: pfr-api giữ token FCM của từng app (PFR/PFP/PFH) và gửi bằng
/// đúng project Firebase của app đó. Bật bằng <c>PhongTot:UsePfrPush</c>.
/// </summary>
public interface IUserPushSender
{
    /// <summary>Gửi cho các <paramref name="userNames"/> cùng một app. Trả về số thiết bị pfr-api báo đã gửi.</summary>
    Task<int> SendAsync(AppType appType, IReadOnlyCollection<string> userNames, PushMessage message, CancellationToken ct);
}

/// <summary>Phát sự kiện realtime (SignalR). Gọi SAU khi đã commit DB.</summary>
public interface IRealtimeNotifier
{
    Task MessageCreatedAsync(MessageDto message, CancellationToken ct);

    Task MessageUpdatedAsync(MessageDto message, CancellationToken ct);

    Task ReadAsync(Guid conversationId, long participantId, long lastMessageId, CancellationToken ct);

    Task ConversationUpdatedAsync(Guid conversationId, IReadOnlyCollection<long> participantIds, CancellationToken ct);

    Task JoinConversationAsync(Guid conversationId, IReadOnlyCollection<long> participantIds, CancellationToken ct);

    /// <summary>Phát "forceLogout" và ngắt mọi kết nối realtime của participant phía server.</summary>
    Task ForceLogoutAsync(long participantId, string reason, CancellationToken ct);

    /// <summary>"typing" tới các kết nối khác trong group hội thoại (trừ mọi kết nối của chính người gõ).</summary>
    Task TypingAsync(Guid conversationId, long participantId, string displayName, CancellationToken ct);

    /// <summary>"conversationUpdated" tới mọi admin đang online (hộp thư chung: Support, Direct của đội admin).</summary>
    Task AdminInboxUpdatedAsync(Guid conversationId, CancellationToken ct);
}

/// <summary>Theo dõi online trong bộ nhớ. Đổi sang Redis chỉ cần cài đặt khác.</summary>
public interface IPresenceTracker
{
    /// <summary>Trả true nếu đây là kết nối đầu tiên (vừa online).</summary>
    bool Connected(long participantId, string connectionId);

    /// <summary>Trả true nếu đây là kết nối cuối cùng (vừa offline).</summary>
    bool Disconnected(long participantId, string connectionId);

    bool IsOnline(long participantId);

    /// <summary>
    /// Kết nối đang hiện trên màn hình và mở hội thoại <paramref name="conversationId"/> (null = không xem hội thoại nào,
    /// app chạy nền, tab ẩn). Client báo qua Hub <c>SetViewing</c>. Bỏ khi kết nối ngắt.
    /// </summary>
    void SetViewing(long participantId, string connectionId, Guid? conversationId);

    /// <summary>
    /// Có kết nối nào của người này đang xem hội thoại không. Dùng để bỏ push: đang xem thì đã thấy tin, không cần thông báo.
    /// Chỉ "online" (còn kết nối) KHÔNG đủ — WebView chạy nền / ở tab khác vẫn giữ kết nối.
    /// </summary>
    bool IsViewing(long participantId, Guid conversationId);

    /// <summary>Throttle typing: trả true nếu được phát (mỗi 3 giây một lần / người / hội thoại).</summary>
    bool TryRegisterTyping(long participantId, Guid conversationId, DateTime utcNow);

    int ConnectionCount { get; }
}

/// <summary>Hàng đợi job nền (Hangfire).</summary>
public interface IBackgroundJobs
{
    void EnqueueMessagePush(long messageId);

    void ScheduleBroadcast(long broadcastId, DateTime runAtUtc);
}

/// <summary>Dữ liệu phòng / tòa nhà từ pfr-api (có cache 5 phút).</summary>
public interface IRoomCatalog
{
    Task<RoomInfo?> GetRoomAsync(string roomId, CancellationToken ct);

    Task<RoomInfo?> GetBuildingAsync(string buildingId, CancellationToken ct);
}

public sealed record RoomInfo(
    string Id,
    string? BuildingId,
    string BuildingName,
    string? RoomTitle,
    string? Address,
    decimal? PriceFrom,
    int? AvailableRooms,
    string? ThumbUrl,
    string? BrokerUserId,
    string? HostUserId,
    IReadOnlyList<string> Tags)
{
    /// <summary>Tên đăng nhập pfr-api của môi giới (pfr-api chỉ trả UserName — quyết định #18).</summary>
    public string? BrokerUserName { get; init; }

    public string? HostUserName { get; init; }

    /// <summary>Link trang tòa nhà trên phongtot.com (server dựng từ pfr-api, không lấy từ client). null = không có.</summary>
    public string? PageUrl { get; init; }
}

public interface IAppointmentGateway
{
    Task<AppointmentInfo?> GetAppointmentAsync(string appointmentId, CancellationToken ct);
}

public sealed record AppointmentInfo(string Id, DateTime Time, string Place, string StatusId, string? RoomId);

public interface IDepositGateway
{
    Task<DepositInfo?> GetDepositAsync(string depositId, CancellationToken ct);
}

public sealed record DepositInfo(string Id, string RoomTitle, decimal Amount, string StatusId, string? CustomerName);

/// <summary>
/// Thông tin tài khoản từ pfr-api (hệ thống Phòng Tốt hiện có): dùng khi người nhận chưa từng vào chat
/// hoặc claim JWT thiếu tên/avatar.
/// </summary>
/// <summary>
/// Đăng nhập bằng tài khoản Phòng Tốt (pfr-api <c>POST /User/Login</c> → SSO). Trả JWT SSO; chat KHÔNG lưu mật khẩu, không lưu token.
/// Lỗi: <c>invalid_credentials</c> (sai tài khoản / mật khẩu / bị khóa), <c>login_unavailable</c> (pfr-api lỗi / chưa cấu hình).
/// </summary>
public interface IPhongTotLogin
{
    Task<Result<string>> LoginAsync(string userName, string password, CancellationToken ct);
}

public interface IUserDirectory
{
    /// <summary>Có <paramref name="userName"/> → /User/GetProfile?userName=; không có → tra theo id (lỗi → null).</summary>
    Task<UserProfile?> GetProfileAsync(string? userId, string? userName, CancellationToken ct);

    Task<IReadOnlyList<UserProfile>> SearchAsync(AppType appType, string keyword, int limit, CancellationToken ct);
}

/// <param name="UserId">Id tài khoản bên pfr-api (claim nameid/sub).</param>
/// <param name="Apps">Các app tài khoản được phép dùng (suy từ role pfr-api).</param>
public sealed record UserProfile(
    string UserId,
    string? UserName,
    string DisplayName,
    string? AvatarUrl,
    string? Phone,
    IReadOnlyCollection<AppType> Apps,
    string? Description);
