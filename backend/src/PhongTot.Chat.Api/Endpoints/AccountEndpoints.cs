using PhongTot.Chat.Api.Auth;
using PhongTot.Chat.Repository.Models;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Devices;
using PhongTot.Chat.Service.Moderation;
using PhongTot.Chat.Service.Participants;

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
            .Produces<BlockStateDto>()
            .ProducesErrors();

        api.MapDelete("/blocks/{participantId:long}", async (long participantId, ICurrentUser user, IModerationService moderation, CancellationToken ct) =>
                (await moderation.UnblockAsync(await user.GetActorAsync(ct), new UnblockUserCommand(participantId), ct)).ToHttp())
            .WithName("UnblockUser")
            .WithTags("Moderation")
            .Produces<BlockStateDto>()
            .ProducesErrors();

        api.MapPost("/devices", async (RegisterDeviceCommand body, ICurrentUser user, IDeviceService devices, CancellationToken ct) =>
                (await devices.RegisterAsync(await user.GetActorAsync(ct), body, ct)).ToHttp())
            .WithName("RegisterDevice")
            .WithTags("Devices")
            .Produces<DeviceRegistrationDto>()
            .ProducesErrors();

        api.MapPost("/devices/unregister", async (UnregisterDeviceRequest body, ICurrentUser user, IDeviceService devices, CancellationToken ct) =>
                (await devices.UnregisterAsync(await user.GetActorAsync(ct), new UnregisterDeviceCommand(body.Token), ct)).ToNoContent())
            .WithName("UnregisterDevice")
            .WithTags("Devices")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesErrors();

        api.MapGet("/participants/search", async (string? appType, string? q, int? limit, ICurrentUser user, IParticipantService participants, CancellationToken ct) =>
                (await participants.SearchAsync(await user.GetActorAsync(ct), new SearchParticipantsQuery(PhongTotApps.Parse(appType), q, limit ?? 20), ct)).ToHttp())
            .RequireAuthorization(ChatPolicies.ChatAdmin)
            .WithName("SearchParticipants")
            .WithTags("Admin")
            .Produces<IReadOnlyList<ParticipantDto>>()
            .ProducesErrors();

        return app;
    }
}
