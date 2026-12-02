using PhongTot.Chat.Api.Auth;
using PhongTot.Chat.Repository.Models;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Devices;
using PhongTot.Chat.Service.Moderation;
using PhongTot.Chat.Service.Participants;
using PhongTot.Chat.Service.Templates;

namespace PhongTot.Chat.Api.Endpoints;

/// <summary>Chặn / bỏ chặn, thiết bị FCM, tìm người nhận (admin).</summary>
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization(ChatPolicies.ChatUser).RequireRateLimiting(RateLimitPolicies.Api);

        api.MapPost("/blocks/{participantId:long}", async (long participantId, Guid conversationId, ICurrentUser user, IModerationService moderation, CancellationToken ct) =>
                (await moderation.BlockAsync(await user.GetActorAsync(ct), new BlockUserCommand(participantId, conversationId), ct)).ToHttp())
            .WithName("BlockUser")
            .WithTags("Moderation")
            .Produces<ResponseDto<BlockStateDto>>()
            .ProducesErrors();

        api.MapDelete("/blocks/{participantId:long}", async (long participantId, ICurrentUser user, IModerationService moderation, CancellationToken ct) =>
                (await moderation.UnblockAsync(await user.GetActorAsync(ct), new UnblockUserCommand(participantId), ct)).ToHttp())
            .WithName("UnblockUser")
            .WithTags("Moderation")
            .Produces<ResponseDto<BlockStateDto>>()
            .ProducesErrors();

        api.MapPost("/devices", async (RegisterDeviceCommand body, ICurrentUser user, IDeviceService devices, CancellationToken ct) =>
                (await devices.RegisterAsync(await user.GetActorAsync(ct), body, ct)).ToHttp())
            .WithName("RegisterDevice")
            .WithTags("Devices")
            .Produces<ResponseDto<DeviceRegistrationDto>>()
            .ProducesErrors();

        api.MapPost("/devices/unregister", async (UnregisterDeviceRequest body, ICurrentUser user, IDeviceService devices, CancellationToken ct) =>
                (await devices.UnregisterAsync(await user.GetActorAsync(ct), new UnregisterDeviceCommand(body.Token), ct)).ToNoContent())
            .WithName("UnregisterDevice")
            .WithTags("Devices")
            .Produces<ResponseDto<object>>()
            .ProducesErrors();

        api.MapGet("/participants/search", async (string? appTypeId, string? q, int? limit, ICurrentUser user, IParticipantService participants, CancellationToken ct) =>
                (await participants.SearchAsync(await user.GetActorAsync(ct), new SearchParticipantsQuery(PhongTotApps.Parse(appTypeId), q, limit ?? 20), ct)).ToHttp())
            .RequireAuthorization(ChatPolicies.ChatAdmin)
            .WithName("SearchParticipants")
            .WithTags("Admin")
            .Produces<ResponseDto<IReadOnlyList<ParticipantDto>>>()
            .ProducesErrors();

        // Tin soạn sẵn của người đang chat: câu hỏi gợi ý (admin đặt) + mẫu tin cá nhân (môi giới / chủ nhà tự quản lý).
        api.MapGet("/templates/mine", async (ICurrentUser user, IMyTemplateService templates, CancellationToken ct) =>
                (await templates.GetAsync(await user.GetActorAsync(ct), ct)).ToHttp())
            .WithName("GetMyTemplates")
            .WithTags("Templates")
            .Produces<ResponseDto<MyTemplatesDto>>()
            .ProducesErrors();

        api.MapPost("/templates/mine", async (MyTemplateRequest body, ICurrentUser user, IMyTemplateService templates, CancellationToken ct) =>
                (await templates.SaveAsync(await user.GetActorAsync(ct), new SaveMyTemplateCommand(null, body.Title, body.Body, body.SortOrder), ct)).ToHttp())
            .WithName("CreateMyTemplate")
            .WithTags("Templates")
            .Produces<ResponseDto<MessageTemplateDto>>()
            .ProducesErrors();

        api.MapPut("/templates/mine/{id:int}", async (int id, MyTemplateRequest body, ICurrentUser user, IMyTemplateService templates, CancellationToken ct) =>
                (await templates.SaveAsync(await user.GetActorAsync(ct), new SaveMyTemplateCommand(id, body.Title, body.Body, body.SortOrder), ct)).ToHttp())
            .WithName("UpdateMyTemplate")
            .WithTags("Templates")
            .Produces<ResponseDto<MessageTemplateDto>>()
            .ProducesErrors();

        api.MapPut("/templates/mine/greeting", async (GreetingRequest body, ICurrentUser user, IMyTemplateService templates, CancellationToken ct) =>
                (await templates.SaveGreetingAsync(await user.GetActorAsync(ct), body.Text, ct)).ToNoContent())
            .WithName("SaveMyGreeting")
            .WithTags("Templates")
            .Produces<ResponseDto<object>>()
            .ProducesErrors();

        // Lời chào của "bên kia" khi mở hội thoại (hiện ở đầu cuộc trò chuyện, không lưu thành tin).
        api.MapGet("/conversations/{id:guid}/greeting", async (Guid id, ICurrentUser user, IMyTemplateService templates, CancellationToken ct) =>
                (await templates.GetConversationGreetingAsync(await user.GetActorAsync(ct), id, ct)).ToHttp())
            .WithName("GetConversationGreeting")
            .WithTags("Templates")
            .Produces<ResponseDto<ConversationGreetingDto>>()
            .ProducesErrors();

        api.MapDelete("/templates/mine/{id:int}", async (int id, ICurrentUser user, IMyTemplateService templates, CancellationToken ct) =>
                (await templates.DeleteAsync(await user.GetActorAsync(ct), id, ct)).ToNoContent())
            .WithName("DeleteMyTemplate")
            .WithTags("Templates")
            .Produces<ResponseDto<object>>()
            .ProducesErrors();

        return app;
    }
}
