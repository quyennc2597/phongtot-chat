using System.Globalization;
using Chat.Auth;
using Chat.Endpoints;
using Chat.Realtime;
using Hdy.Common.Auditing;
using Hdy.Dto.Models;
using Hdy.Service.Abstractions;
using Hdy.Service.Admin;
using Hdy.Service.Common;
using Hdy.Service.Conversations;
using Hdy.Service.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Chat.Hubs;

/// <summary>
/// Hub mỏng tại /hubs/chat: đọc Actor rồi gọi I*Service. Không truy cập DB, không có nghiệp vụ ở đây.
/// - Kết nối: tự join <c>user:{participantId}</c>, <c>conv:{id}</c> cho mọi hội thoại; admin join thêm <c>admins</c> (H-03).
/// - Mỗi lần gọi: token hết hạn → gửi <c>forceLogout {reason:"token_expired"}</c>, ném HubException("token_expired"),
///   rồi mới ngắt kết nối (BUG-006, quyết định #25). Ngoài ra MapHub bật CloseOnAuthenticationExpiration (#29).
/// - Rate limit mọi method (S-12): gửi tin 20/10s; các method khác dùng bucket riêng.
/// </summary>
[Authorize(Policy = ChatPolicies.ChatUser)]
public sealed partial class ChatHub(
    ActorResolver resolver,
    IConversationService conversations,
    IPresenceTracker presence,
    ConnectionRegistry registry,
    HubSendRateLimiter rateLimiter,
    ChatMetrics metrics,
    IClock clock,
    AuditUser auditUser,
    ILogger<ChatHub> logger) : Hub
{
    private const string ActorKey = "actor";
    private const string ExpKey = "exp";
    private const string ConversationsKey = "conversations";
    private const string AuditUserKey = "audit-user";
    private static readonly TimeSpan _abortDelay = TimeSpan.FromMilliseconds(500);

    public override async Task OnConnectedAsync()
    {
        var ct = Context.ConnectionAborted;
        var result = await resolver.ResolveAsync(Context.User!, Context.GetHttpContext(), ct);
        if (!result.IsSuccess)
        {
            LogRejected(logger, result.Error!.Code);
            Context.Abort();
            return;
        }

        var actor = result.Value!;
        Context.Items[ActorKey] = actor;
        Context.Items[ExpKey] = ReadExp();
        Context.Items[AuditUserKey] = auditUser.UserName;
        registry.Add(actor.ParticipantId, Context);
        await Groups.AddToGroupAsync(Context.ConnectionId, ChatGroups.User(actor.ParticipantId), ct);
        if (actor.IsAdmin)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, ChatGroups.Admins, ct);
        }

        var conversationIds = await conversations.GetMyConversationIdsAsync(actor, ct);
        Context.Items[ConversationsKey] = conversationIds;
        foreach (var id in conversationIds)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, ChatGroups.Conversation(id), ct);
        }

        if (presence.Connected(actor.ParticipantId, Context.ConnectionId))
        {
            await BroadcastPresenceAsync(actor.ParticipantId, conversationIds, online: true);
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.Items.TryGetValue(ActorKey, out var value) && value is Actor actor)
        {
            registry.Remove(actor.ParticipantId, Context.ConnectionId);
            if (presence.Disconnected(actor.ParticipantId, Context.ConnectionId)
                && Context.Items.TryGetValue(ConversationsKey, out var ids) && ids is IReadOnlyList<Guid> conversationIds)
            {
                await BroadcastPresenceAsync(actor.ParticipantId, conversationIds, online: false);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>Gửi tin. Trả { messageId, clientMsgId, createdAt, duplicate }.</summary>
    [HubMethodName("SendMessage")]
    public async Task<SendMessageResult> SendMessageAsync(SendMessageRequest request, IMessageService messages)
    {
        var actor = await EnsureActiveAsync(HubSendRateLimiter.Bucket.Send);
        var result = await messages.SendAsync(
            actor,
            new SendMessageCommand(request.ConversationId, request.ClientMsgId, request.TypeId, request.Content, request.PayloadJson(), request.ReplyToMessageId),
            Context.ConnectionAborted);
        var value = Unwrap(result);
        if (!value.Duplicate)
        {
            metrics.MessageSent("hub");
        }

        return value;
    }

    [HubMethodName("MarkRead")]
    public async Task MarkReadAsync(Guid conversationId, long lastMessageId, IMessageService messages)
    {
        var actor = await EnsureActiveAsync(HubSendRateLimiter.Bucket.Other);
        Unwrap(await messages.MarkReadAsync(actor, new MarkReadCommand(conversationId, lastMessageId), Context.ConnectionAborted));
    }

    /// <summary>Đang gõ — throttle + quyền nằm trong <see cref="IMessageService.NotifyTypingAsync"/>.</summary>
    [HubMethodName("Typing")]
    public async Task TypingAsync(Guid conversationId, IMessageService messages)
    {
        var actor = await EnsureActiveAsync(HubSendRateLimiter.Bucket.Other);
        Unwrap(await messages.NotifyTypingAsync(actor, new NotifyTypingCommand(conversationId), Context.ConnectionAborted));
    }

    /// <summary>(Admin) Theo dõi realtime một hội thoại không phải của mình (giám sát chỉ đọc). Ghi audit.</summary>
    [HubMethodName("JoinConversation")]
    public async Task JoinConversationAsync(Guid conversationId, IAdminService adminService)
    {
        var actor = await EnsureActiveAsync(HubSendRateLimiter.Bucket.Other);
        Unwrap(await adminService.WatchConversationAsync(actor, new WatchConversationCommand(conversationId), Context.ConnectionAborted));
        await Groups.AddToGroupAsync(Context.ConnectionId, ChatGroups.Conversation(conversationId), Context.ConnectionAborted);
    }

    [HubMethodName("LeaveConversation")]
    public async Task LeaveConversationAsync(Guid conversationId)
    {
        await EnsureActiveAsync(HubSendRateLimiter.Bucket.Other);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, ChatGroups.Conversation(conversationId), Context.ConnectionAborted);
    }

    /// <summary>
    /// Client báo hội thoại đang mở trên màn hình (null = không xem hội thoại nào / app chạy nền / tab ẩn).
    /// Chỉ ảnh hưởng push của chính người gọi (đang xem thì không push), nên không cần kiểm tra thành viên.
    /// </summary>
    [HubMethodName("SetViewing")]
    public async Task SetViewingAsync(Guid? conversationId)
    {
        var actor = await EnsureActiveAsync(HubSendRateLimiter.Bucket.Other);
        presence.SetViewing(actor.ParticipantId, Context.ConnectionId, conversationId);
    }

    private async Task<Actor> EnsureActiveAsync(HubSendRateLimiter.Bucket bucket)
    {
        if (Context.Items.TryGetValue(ExpKey, out var exp) && exp is long expUnix
            && DateTimeOffset.FromUnixTimeSeconds(expUnix) <= new DateTimeOffset(clock.UtcNow))
        {
            // Gửi tín hiệu + trả lỗi TRƯỚC, ngắt sau (completion message phải tới được client).
            await Clients.Caller.SendAsync(ChatEvents.ForceLogout, new ForceLogoutEvent("token_expired"));
            var context = Context;
            _ = Task.Delay(_abortDelay).ContinueWith(_ => context.Abort(), TaskScheduler.Default);
            throw new HubException("token_expired");
        }

        if (!Context.Items.TryGetValue(ActorKey, out var value) || value is not Actor actor)
        {
            Context.Abort();
            throw new HubException("unauthenticated");
        }

        // Mỗi lời gọi hub có scope DI riêng → đặt lại người thao tác (CreatedBy / UpdatedBy) đã xác định lúc kết nối.
        auditUser.Set(Context.Items.TryGetValue(AuditUserKey, out var who) ? who as string : null);

        if (!rateLimiter.TryAcquire(actor.ParticipantId, bucket))
        {
            throw new HubException("rate_limited");
        }

        return actor;
    }

    private long? ReadExp()
    {
        var raw = Context.User?.FindFirst("exp")?.Value;
        return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var exp) ? exp : null;
    }

    private Task BroadcastPresenceAsync(long participantId, IReadOnlyList<Guid> conversationIds, bool online)
    {
        if (conversationIds.Count == 0)
        {
            return Task.CompletedTask;
        }

        var groups = conversationIds.Select(ChatGroups.Conversation).ToList();
        return Clients.Groups(groups).SendAsync(ChatEvents.Presence, new PresenceEvent(participantId, online));
    }

    /// <summary>Lỗi nghiệp vụ → HubException với message = mã lỗi ổn định (client so khớp).</summary>
    private static T Unwrap<T>(Result<T> result) =>
        result.IsSuccess ? result.Value! : throw new HubException(result.Error!.Code);

    [LoggerMessage(EventId = 9001, Level = LogLevel.Information, Message = "Từ chối kết nối Hub: {Code}")]
    private static partial void LogRejected(ILogger logger, string code);
}
