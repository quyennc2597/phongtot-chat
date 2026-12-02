using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Policies;

/// <summary>
/// Ma trận quyền nhắn tin (PROMPT mục 4). MỌI thao tác gửi / đọc / xem đều phải đi qua đây — kiểm tra ở SERVER.
/// <code>
/// Người gửi →  | Customer | Broker | Host | Admin(Hỗ trợ)
/// Customer     |    ✗     |   ✓    |  ✗   |  ✓
/// Broker       |    ✓     |   ✗    |  ✓   |  ✓
/// Host         |    ✗     |   ✓    |  ✗   |  ✓
/// Admin        |    ✓     |   ✓    |  ✓   |  ✗
/// </code>
/// </summary>
public static class ChatPolicy
{
    /// <summary>Có được mở hội thoại 1-1 (Direct) với người thuộc app <paramref name="target"/> không.</summary>
    public static bool CanStartDirect(AppType sender, AppType target) => (sender, target) switch
    {
        (AppType.Customer, AppType.Broker) => true,
        (AppType.Broker, AppType.Customer) => true,
        (AppType.Broker, AppType.Host) => true,
        (AppType.Host, AppType.Broker) => true,
        (AppType.Admin, AppType.Customer or AppType.Broker or AppType.Host) => true,
        _ => false,
    };

    /// <summary>Customer/Broker/Host được nhắn vào hộp thư hỗ trợ.</summary>
    public static bool CanStartSupport(AppType sender) => sender is AppType.Customer or AppType.Broker or AppType.Host;

    /// <summary>Xem tin: thành viên, hoặc admin (giám sát chỉ đọc mọi hội thoại).</summary>
    public static bool CanRead(Actor actor, Conversation conversation) =>
        !actor.IsBanned && (conversation.IsMember(actor.ParticipantId) || actor.IsAdmin);

    /// <summary>
    /// Gửi tin: thành viên; admin được gửi vào hội thoại Support (tự thêm làm thành viên) và hội thoại Direct do admin mở
    /// (của chung đội admin — KHÔNG thêm làm thành viên). Admin KHÔNG được gửi vào hội thoại Customer↔Broker / Broker↔Host (chỉ giám sát).
    /// </summary>
    public static bool CanSend(Actor actor, Conversation conversation)
    {
        if (actor.IsBanned)
        {
            return false;
        }

        if (conversation.IsMember(actor.ParticipantId))
        {
            return true;
        }

        return actor.IsAdmin && (conversation.TypeId == ConversationType.Support || conversation.IsAdminShared);
    }

    /// <summary>
    /// Kiểm tra đầy đủ trước khi gửi: quyền (<see cref="CanSend"/>), hội thoại bị khóa, người gửi bị hạn chế.
    /// Chặn (UserBlocks) kiểm tra ở service vì cần DB.
    /// </summary>
    public static Error? CheckSend(Actor actor, ChatParticipant sender, Conversation conversation)
    {
        if (!CanSend(actor, conversation))
        {
            return Error.Forbidden("policy_denied", "Bạn chỉ có quyền xem cuộc trò chuyện này.");
        }

        if (conversation.StatusId == ConversationStatus.Locked)
        {
            return Error.Forbidden(DomainErrors.ConversationLocked, "Cuộc trò chuyện đã bị khóa.");
        }

        if (sender.StatusId != ParticipantStatus.Active)
        {
            return Error.Forbidden(DomainErrors.ParticipantRestricted, "Tài khoản đang bị hạn chế nhắn tin.");
        }

        return null;
    }

    /// <summary>Báo cáo tin: là thành viên hội thoại và tin không phải của mình / không phải tin hệ thống.</summary>
    public static bool CanReport(Actor actor, Conversation conversation, Message message) =>
        conversation.IsMember(actor.ParticipantId)
        && message.ConversationId == conversation.Id
        && message.SenderParticipantId is { } senderId
        && senderId != actor.ParticipantId;

    /// <summary>Chặn: hai người cùng ở trong một hội thoại Direct; không chặn được admin / Phòng Tốt Hỗ trợ.</summary>
    public static bool CanBlock(Actor actor, ChatParticipant target, Conversation sharedConversation) =>
        !target.IsAdmin
        && target.Id != actor.ParticipantId
        && sharedConversation.TypeId == ConversationType.Direct
        && sharedConversation.IsMember(actor.ParticipantId)
        && sharedConversation.IsMember(target.Id);

    /// <summary>Ẩn tin, khóa hội thoại, hạn chế tài khoản, xử lý báo cáo, mẫu tin, thông báo hàng loạt.</summary>
    public static bool CanModerate(Actor actor) => actor.IsAdmin;

    /// <summary>Giám sát (chỉ đọc) mọi hội thoại.</summary>
    public static bool CanMonitor(Actor actor) => actor.IsAdmin;

    /// <summary>Kiểm tra đầy đủ trước khi mở hội thoại 1-1, kể cả trạng thái và chặn.</summary>
    public static Error? CheckStartDirect(ChatParticipant sender, ChatParticipant target)
    {
        if (sender.Id == target.Id)
        {
            return Error.Validation("self_conversation", "Không thể nhắn cho chính mình.");
        }

        if (!CanStartDirect(sender.AppTypeId, target.AppTypeId))
        {
            return Error.Forbidden(
                "policy_denied",
                sender.AppTypeId == AppType.Customer && target.AppTypeId == AppType.Host
                    ? "Khách thuê không nhắn trực tiếp cho chủ nhà. Vui lòng liên hệ môi giới hoặc Phòng Tốt Hỗ trợ."
                    : "Bạn không được phép nhắn tin cho người này.");
        }

        if (sender.StatusId != ParticipantStatus.Active)
        {
            return Error.Forbidden("participant_restricted", "Tài khoản đang bị hạn chế nhắn tin.");
        }

        if (target.StatusId == ParticipantStatus.Banned)
        {
            return Error.Forbidden("target_unavailable", "Người nhận hiện không thể nhận tin nhắn.");
        }

        return null;
    }
}
