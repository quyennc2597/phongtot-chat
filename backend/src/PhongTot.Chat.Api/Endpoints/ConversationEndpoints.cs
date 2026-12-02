using PhongTot.Chat.Api.Auth;
using PhongTot.Chat.Api.Json;
using PhongTot.Chat.Api.Realtime;
using PhongTot.Chat.Repository.Models;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Conversations;
using PhongTot.Chat.Service.Messages;
using PhongTot.Chat.Service.Moderation;

namespace PhongTot.Chat.Api.Endpoints;

/// <summary>Hội thoại, tin nhắn, đã đọc, đồng bộ, báo cáo (PROMPT mục 9).</summary>
public static class ConversationEndpoints
{
    public static IEndpointRouteBuilder MapConversationEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization(ChatPolicies.ChatUser).RequireRateLimiting(RateLimitPolicies.Api).WithTags("Conversations");

        api.MapGet("/conversations", async (string? cursor, string? filter, string? role, string? q, int? limit, ICurrentUser user, IConversationService conversations, CancellationToken ct) =>
            {
                // C-02: filter=all|unread|support hoặc 0|1|2, không phân biệt hoa thường.
                var parsedFilter = ConversationFilter.All;
                if (!string.IsNullOrWhiteSpace(filter) && !EnumQuery.TryParse(filter, out parsedFilter))
                {
                    return Error.Validation("invalid_filter", "filter phải là all|unread|support.").ToProblem();
                }

                var actor = await user.GetActorAsync(ct);
                var query = new GetMyConversationsQuery(cursor, parsedFilter, PhongTotApps.Parse(role), q, limit ?? 30);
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

        api.MapGet("/unread-count", async (ICurrentUser user, IMessageService messages, CancellationToken ct) =>
                (await messages.GetUnreadCountAsync(await user.GetActorAsync(ct), new GetUnreadCountQuery(), ct)).ToHttp())
            .WithName("GetUnreadCount")
            .Produces<ResponseDto<UnreadCountDto>>();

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
