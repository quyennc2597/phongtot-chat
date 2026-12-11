using Chat.Auth;
using Chat.Json;
using Chat.Realtime;
using Hdy.Dto.Models;
using Hdy.Service.Abstractions;
using Hdy.Service.Common;
using Hdy.Service.Conversations;
using Hdy.Service.Integrations.PhongTot;
using Hdy.Service.Messages;
using Hdy.Service.Moderation;
using Microsoft.Extensions.Options;

namespace Chat.Endpoints;

/// <summary>Hội thoại, tin nhắn, đã đọc, đồng bộ, báo cáo (PROMPT mục 9).</summary>
public static class ConversationEndpoints
{
    public static IEndpointRouteBuilder MapConversationEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization(ChatPolicies.ChatUser).RequireRateLimiting(RateLimitPolicies.Api).WithTags("Conversations");

        api.MapGet("/conversations", async (string? cursor, string? filter, string? role, string? q, int? limit, string? assigned, ICurrentUser user, IConversationService conversations, CancellationToken ct) =>
            {
                // C-02: filter=all|unread|support hoặc 0|1|2, không phân biệt hoa thường.
                var parsedFilter = ConversationFilter.All;
                if (!string.IsNullOrWhiteSpace(filter) && !EnumQuery.TryParse(filter, out parsedFilter))
                {
                    return Error.Validation("invalid_filter", "filter phải là all|unread|support.").ToProblem();
                }

                // D-046 (admin): assigned=all|unassigned|mine|others.
                var parsedAssigned = AdminAssignment.All;
                if (!string.IsNullOrWhiteSpace(assigned) && !EnumQuery.TryParse(assigned, out parsedAssigned))
                {
                    return Error.Validation("invalid_assigned", "assigned phải là all|unassigned|mine|others.").ToProblem();
                }

                var actor = await user.GetActorAsync(ct);
                var query = new GetMyConversationsQuery(cursor, parsedFilter, PhongTotApps.Parse(role), q, limit ?? 30, parsedAssigned);
                return (await conversations.GetMyAsync(actor, query, ct)).ToHttp();
            })
            .WithName("GetMyConversations")
            .Produces<ResponseDto<ConversationPage>>()
            .ProducesErrors();

        api.MapPost("/conversations", async (StartConversationCommand body, ICurrentUser user, IConversationService conversations, CancellationToken ct) =>
                (await conversations.StartAsync(await user.GetActorAsync(ct), body, ct)).ToHttp())
            .WithName("StartConversation")
            .Produces<ResponseDto<ConversationListItemDto>>()
            .ProducesErrors();

        api.MapGet("/conversations/{id:guid}", async (Guid id, ICurrentUser user, IConversationService conversations, CancellationToken ct) =>
                (await conversations.GetAsync(await user.GetActorAsync(ct), new GetConversationQuery(id), ct)).ToHttp())
            .WithName("GetConversation")
            .Produces<ResponseDto<ConversationDetailDto>>()
            .ProducesErrors();

        api.MapGet("/conversations/{id:guid}/room", async (Guid id, ICurrentUser user, IConversationService conversations, CancellationToken ct) =>
                (await conversations.GetRoomAsync(await user.GetActorAsync(ct), new GetConversationRoomQuery(id), ct)).ToHttp())
            .WithName("GetConversationRoom")
            .Produces<ResponseDto<ConversationRoomDto>>()
            .ProducesErrors();

        api.MapGet("/conversations/{id:guid}/messages", async (Guid id, long? before, int? limit, ICurrentUser user, IMessageService messages, CancellationToken ct) =>
                (await messages.GetMessagesAsync(await user.GetActorAsync(ct), new GetMessagesQuery(id, before, limit ?? 30), ct)).ToHttp())
            .WithName("GetMessages")
            .Produces<ResponseDto<MessagePage>>()
            .ProducesErrors();

        api.MapPost("/conversations/{id:guid}/messages", async (Guid id, SendMessageRequest body, ICurrentUser user, IMessageService messages, ChatMetrics metrics, CancellationToken ct) =>
            {
                var result = await messages.SendAsync(
                    await user.GetActorAsync(ct),
                    new SendMessageCommand(id, body.ClientMsgId, body.TypeId, body.Content, body.PayloadJson(), body.ReplyToMessageId),
                    ct);
                if (result is { IsSuccess: true, Value.Duplicate: false })
                {
                    metrics.MessageSent("rest");
                }

                return result.ToHttp();
            })
            .WithName("SendMessage")
            .RequireRateLimiting(RateLimitPolicies.Send)
            .Produces<ResponseDto<SendMessageResult>>()
            .ProducesErrors();

        api.MapPost("/conversations/{id:guid}/read", async (Guid id, MarkReadRequest body, ICurrentUser user, IMessageService messages, CancellationToken ct) =>
                (await messages.MarkReadAsync(await user.GetActorAsync(ct), new MarkReadCommand(id, body.LastMessageId), ct)).ToNoContent())
            .WithName("MarkRead")
            .Produces<ResponseDto<object>>()
            .ProducesErrors();

        // Khách mở chat từ trang phongtot.com (?page=) → tin hệ thống "Khách đang xem: …" (chỉ link thuộc PhongTot:PageHosts).
        api.MapPost("/conversations/{id:guid}/page-view", async (Guid id, PageViewRequest body, ICurrentUser user, IMessageService messages, IOptions<PhongTotOptions> options, CancellationToken ct) =>
                (await messages.NotePageViewAsync(await user.GetActorAsync(ct), new NotePageViewCommand(id, body.Url), options.Value.PageHosts, ct)).ToHttp())
            .WithName("NotePageView")
            .Produces<ResponseDto<bool>>()
            .ProducesErrors();

        // Luồng cũ (giữ nguyên): tổng chưa đọc của vai trò đang đăng nhập — web chat + app đang dùng.
        api.MapGet("/unread-count", async (ICurrentUser user, IMessageService messages, CancellationToken ct) =>
                (await messages.GetUnreadCountAsync(await user.GetActorAsync(ct), new GetUnreadCountQuery(), ct)).ToHttp())
            .WithName("GetUnreadCount")
            .Produces<ResponseDto<UnreadCountDto>>();

        // API thêm: tổng số tin nhắn chưa đọc của tài khoản. Chỉ đọc: không tạo tài khoản chat.
        // role=customer|broker|host|admin (hoặc PFR|PFP|PFH|PFW), không truyền → X-App-Type / ?app= / suy từ role trong token.
        // Tài khoản phải có quyền vai trò đó (403 app_not_allowed); chưa từng dùng chat ở vai trò đó → 0. Đếm tối đa 100 ("99+").
        api.MapGet("/messages/unread-total", async (string? role, HttpContext http, IMessageService messages, IOptions<AuthOptions> auth, CancellationToken ct) =>
            {
                var adminRoles = auth.Value.EffectiveAdminRoles();
                var identity = ChatIdentityReader.Read(http.User, string.IsNullOrWhiteSpace(role) ? http : null, adminRoles);
                if (!identity.IsSuccess)
                {
                    return identity.Error!.ToProblem();
                }

                var app = identity.Value!.AppTypeId;
                if (!string.IsNullOrWhiteSpace(role))
                {
                    if (PhongTotApps.Parse(role) is not { } requested)
                    {
                        return Error.Validation("invalid_role", "role phải là customer|broker|host|admin (hoặc PFR|PFP|PFH|PFW).").ToProblem();
                    }

                    if (!AuthEndpoints.AllowedChatApps(http.User, identity.Value.Roles, adminRoles).Contains(requested))
                    {
                        return Error.Forbidden("app_not_allowed", "Tài khoản không có quyền vai trò này.").ToProblem();
                    }

                    app = requested;
                }

                var query = new UnreadCountForQuery(identity.Value.UserId, identity.Value.UserName, app);
                return (await messages.GetUnreadCountForAsync(query, ct)).ToHttp();
            })
            .WithName("GetUnreadTotal")
            .Produces<ResponseDto<UnreadTotalDto>>()
            .ProducesErrors();

        api.MapGet("/sync", async (long? sinceMessageId, ICurrentUser user, IMessageService messages, CancellationToken ct) =>
                (await messages.SyncAsync(await user.GetActorAsync(ct), new SyncMessagesQuery(sinceMessageId ?? 0), ct)).ToHttp())
            .WithName("Sync")
            .Produces<ResponseDto<SyncResult>>()
            .ProducesErrors();

        api.MapPost("/messages/{id:long}/report", async (long id, ReportRequest body, ICurrentUser user, IModerationService moderation, CancellationToken ct) =>
                (await moderation.ReportAsync(await user.GetActorAsync(ct), new ReportMessageCommand(id, body.Reason, body.Note), ct)).ToHttp())
            .WithName("ReportMessage")
            .WithTags("Moderation")
            .Produces<ResponseDto<ReportMessageResult>>()
            .ProducesErrors();

        return app;
    }
}
