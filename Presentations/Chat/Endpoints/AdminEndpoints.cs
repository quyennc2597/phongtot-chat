using Chat.Auth;
using Hdy.Common.Enums;
using Hdy.Dto.Models;
using Hdy.Service.Abstractions;
using Hdy.Service.Admin;
using Hdy.Service.Admin.Reports;
using Hdy.Service.Admin.Templates;
using Hdy.Service.Common;

namespace Chat.Endpoints;

/// <summary>/api/admin/* — chỉ ChatAdmin. Mọi thao tác ghi đều ghi AdminAuditLogs (trong service).</summary>
public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin")
            .RequireAuthorization(ChatPolicies.ChatAdmin)
            .RequireRateLimiting(RateLimitPolicies.Api)
            .WithTags("Admin");

        admin.MapGet("/monitor/conversations", async (bool? flagged, string? pair, string? q, string? cursor, int? limit, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.MonitorConversationsAsync(await user.GetActorAsync(ct), new MonitorConversationsQuery(flagged, pair, q, cursor, limit ?? 30), ct)).ToHttp())
            .WithName("MonitorConversations")
            .Produces<ResponseDto<ConversationPage>>()
            .ProducesErrors();

        // ---- Báo cáo quản lý tin nhắn (D-038). from/to: yyyy-MM-dd theo giờ máy chủ, gồm cả 2 đầu; bỏ trống = 30 ngày gần nhất.
        var stats = admin.MapGroup("/stats").WithTags("AdminReports");
        stats.MapGet("/messages", async (DateOnly? from, DateOnly? to, ICurrentUser user, IReportService reports, CancellationToken ct) =>
                (await reports.GetMessageVolumeAsync(await user.GetActorAsync(ct), new ReportPeriodQuery(from, to), ct)).ToHttp())
            .WithName("ReportMessageVolume")
            .Produces<ResponseDto<MessageVolumeReport>>()
            .ProducesErrors();
        stats.MapGet("/support", async (DateOnly? from, DateOnly? to, ICurrentUser user, IReportService reports, CancellationToken ct) =>
                (await reports.GetSupportAsync(await user.GetActorAsync(ct), new ReportPeriodQuery(from, to), ct)).ToHttp())
            .WithName("ReportSupport")
            .Produces<ResponseDto<SupportReport>>()
            .ProducesErrors();
        stats.MapGet("/responders", async (DateOnly? from, DateOnly? to, ICurrentUser user, IReportService reports, CancellationToken ct) =>
                (await reports.GetRespondersAsync(await user.GetActorAsync(ct), new ReportPeriodQuery(from, to), ct)).ToHttp())
            .WithName("ReportResponders")
            .Produces<ResponseDto<ResponderReport>>()
            .ProducesErrors();
        stats.MapGet("/backlog", async (int? minWaitMinutes, int? limit, ICurrentUser user, IReportService reports, CancellationToken ct) =>
                (await reports.GetBacklogAsync(await user.GetActorAsync(ct), new BacklogQuery(minWaitMinutes, limit), ct)).ToHttp())
            .WithName("ReportBacklog")
            .Produces<ResponseDto<BacklogReport>>()
            .ProducesErrors();
        stats.MapGet("/moderation", async (DateOnly? from, DateOnly? to, ICurrentUser user, IReportService reports, CancellationToken ct) =>
                (await reports.GetModerationAsync(await user.GetActorAsync(ct), new ReportPeriodQuery(from, to), ct)).ToHttp())
            .WithName("ReportModeration")
            .Produces<ResponseDto<ModerationReport>>()
            .ProducesErrors();

        // D-047: nhân viên hỗ trợ để "Chuyển cho nhân viên khác".
        admin.MapGet("/staff", async (ICurrentUser user, ISupportStaffService staff, CancellationToken ct) =>
                (await staff.GetAsync(await user.GetActorAsync(ct), ct)).ToHttp())
            .WithName("GetSupportStaff")
            .Produces<ResponseDto<IReadOnlyList<SupportStaffDto>>>()
            .ProducesErrors();

        admin.MapGet("/counts", async (ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.GetCountsAsync(await user.GetActorAsync(ct), new GetAdminCountsQuery(), ct)).ToHttp())
            .WithName("GetAdminCounts")
            .Produces<ResponseDto<MonitorCountsDto>>()
            .ProducesErrors();

        admin.MapPost("/conversations", async (AdminStartConversationCommand body, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
            {
                var result = await adminService.StartConversationAsync(await user.GetActorAsync(ct), body, ct);
                if (!result.IsSuccess)
                {
                    return result.Error!.ToProblem();
                }

                // BUG-004 / #23: tạo mới → 201 + Location; dùng lại hội thoại cũ → 200.
                return result.Value!.Created
                    ? ApiResults.Created($"/api/conversations/{result.Value.Conversation.Id:D}", result.Value)
                    : ApiResults.Ok(result.Value);
            })
            .WithName("AdminStartConversation")
            .RequireRateLimiting(RateLimitPolicies.Send)
            .Produces<ResponseDto<AdminStartConversationResult>>(StatusCodes.Status201Created)
            .Produces<ResponseDto<AdminStartConversationResult>>()
            .ProducesErrors();

        admin.MapPost("/conversations/{id:guid}/watch", async (Guid id, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.WatchConversationAsync(await user.GetActorAsync(ct), new WatchConversationCommand(id), ct)).ToNoContent())
            .WithName("WatchConversation")
            .Produces<ResponseDto<object>>()
            .ProducesErrors();

        admin.MapPost("/conversations/{id:guid}/lock", async (Guid id, LockRequest? body, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.LockConversationAsync(await user.GetActorAsync(ct), new LockConversationCommand(id, body?.Locked ?? true, body?.Reason), ct)).ToHttp())
            .WithName("LockConversation")
            .Produces<ResponseDto<ConversationStateDto>>()
            .ProducesErrors();

        admin.MapPost("/conversations/{id:guid}/resolve", async (Guid id, ResolveRequest? body, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.ResolveConversationAsync(await user.GetActorAsync(ct), new ResolveConversationCommand(id, body?.Resolved ?? true, body?.Unflag ?? false), ct)).ToHttp())
            .WithName("ResolveConversation")
            .Produces<ResponseDto<ConversationStateDto>>()
            .ProducesErrors();

        admin.MapPost("/conversations/{id:guid}/assign", async (Guid id, AssignRequest? body, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.AssignConversationAsync(await user.GetActorAsync(ct), new AssignConversationCommand(id, body?.AdminParticipantId), ct)).ToHttp())
            .WithName("AssignConversation")
            .Produces<ResponseDto<ConversationStateDto>>()
            .ProducesErrors();

        admin.MapPost("/messages/{id:long}/hide", async (long id, HideMessageRequest? body, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.HideMessageAsync(await user.GetActorAsync(ct), new HideMessageCommand(id, body?.Reason), ct)).ToNoContent())
            .WithName("HideMessage")
            .Produces<ResponseDto<object>>()
            .ProducesErrors();

        admin.MapPost("/messages/{id:long}/dismiss-flag", async (long id, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.DismissMessageFlagAsync(await user.GetActorAsync(ct), new DismissMessageFlagCommand(id), ct)).ToNoContent())
            .WithName("DismissMessageFlag")
            .Produces<ResponseDto<object>>()
            .ProducesErrors();

        admin.MapPost("/participants/{id:long}/restrict", async (long id, RestrictRequest body, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.RestrictParticipantAsync(await user.GetActorAsync(ct), new RestrictParticipantCommand(id, body.StatusId, body.Reason, body.ForceLogout), ct)).ToHttp())
            .WithName("RestrictParticipant")
            .Produces<ResponseDto<ParticipantStateDto>>()
            .ProducesErrors();

        admin.MapPost("/reports/{id:long}/resolve", async (long id, ResolveReportRequest body, ICurrentUser user, IAdminService adminService, CancellationToken ct) =>
                (await adminService.ResolveReportAsync(await user.GetActorAsync(ct), new ResolveReportCommand(id, body.Accepted, body.HideMessage), ct)).ToHttp())
            .WithName("ResolveReport")
            .Produces<ResponseDto<ReportStateDto>>()
            .ProducesErrors();

        // typeId: "admin" (mặc định — mẫu tin admin), "quick" (câu hỏi gợi ý), "all" (cả hai).
        admin.MapGet("/templates", async (string? targetAppTypeId, bool? includeInactive, string? typeId, ICurrentUser user, ITemplateService templates, CancellationToken ct) =>
                (await templates.GetAsync(await user.GetActorAsync(ct), new GetTemplatesQuery(PhongTotApps.Parse(targetAppTypeId), includeInactive ?? false, KindsOf(typeId)), ct)).ToHttp())
            .WithName("GetTemplates")
            .Produces<ResponseDto<IReadOnlyList<MessageTemplateDto>>>()
            .ProducesErrors();

        admin.MapPost("/templates", async (TemplateRequest body, ICurrentUser user, ITemplateService templates, CancellationToken ct) =>
                (await templates.SaveAsync(await user.GetActorAsync(ct), new SaveTemplateCommand(null, body.Title, body.Body, body.TargetAppTypeId, body.IsActive, body.SortOrder, body.TypeId ?? TemplateKind.AdminReply), ct)).ToHttp())
            .WithName("CreateTemplate")
            .Produces<ResponseDto<MessageTemplateDto>>()
            .ProducesErrors();

        admin.MapPut("/templates/{id:int}", async (int id, TemplateRequest body, ICurrentUser user, ITemplateService templates, CancellationToken ct) =>
                (await templates.SaveAsync(await user.GetActorAsync(ct), new SaveTemplateCommand(id, body.Title, body.Body, body.TargetAppTypeId, body.IsActive, body.SortOrder, body.TypeId ?? TemplateKind.AdminReply), ct)).ToHttp())
            .WithName("UpdateTemplate")
            .Produces<ResponseDto<MessageTemplateDto>>()
            .ProducesErrors();

        admin.MapDelete("/templates/{id:int}", async (int id, ICurrentUser user, ITemplateService templates, CancellationToken ct) =>
                (await templates.DeleteAsync(await user.GetActorAsync(ct), id, ct)).ToNoContent())
            .WithName("DeleteTemplate")
            .Produces<ResponseDto<object>>()
            .ProducesErrors();

        admin.MapPost("/broadcasts", async (CreateBroadcastCommand body, ICurrentUser user, IBroadcastService broadcasts, CancellationToken ct) =>
                (await broadcasts.CreateAsync(await user.GetActorAsync(ct), body, ct)).ToHttp())
            .WithName("CreateBroadcast")
            .Produces<ResponseDto<BroadcastDto>>()
            .ProducesErrors();

        return app;
    }

    private static TemplateKind[] KindsOf(string? kind) => kind?.Trim().ToLowerInvariant() switch
    {
        "quick" => [TemplateKind.QuickQuestion],
        "greeting" => [TemplateKind.Greeting],
        "all" => [TemplateKind.AdminReply, TemplateKind.QuickQuestion, TemplateKind.Greeting],
        _ => [TemplateKind.AdminReply],
    };
}
