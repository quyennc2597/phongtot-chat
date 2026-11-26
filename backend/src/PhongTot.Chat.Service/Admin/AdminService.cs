using FluentValidation;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Conversations;
using PhongTot.Chat.Service.Messages;
using PhongTot.Chat.Service.Participants;

namespace PhongTot.Chat.Service.Admin;

/// <summary>Nghiệp vụ quản trị: mở hội thoại, kiểm duyệt, khóa / xử lý / giao hội thoại, hạn chế tài khoản, giám sát.</summary>
public interface IAdminService
{
    /// <summary>"Nhắn tin mới": mở hội thoại 1-1 với người dùng bất kỳ (+ tin đầu tuỳ chọn).</summary>
    Task<Result<AdminStartConversationResult>> StartConversationAsync(Actor actor, AdminStartConversationCommand command, CancellationToken ct);

    Task<Result<Unit>> HideMessageAsync(Actor actor, HideMessageCommand command, CancellationToken ct);

    Task<Result<ConversationStateDto>> LockConversationAsync(Actor actor, LockConversationCommand command, CancellationToken ct);

    Task<Result<ConversationStateDto>> ResolveConversationAsync(Actor actor, ResolveConversationCommand command, CancellationToken ct);

    Task<Result<ConversationStateDto>> AssignConversationAsync(Actor actor, AssignConversationCommand command, CancellationToken ct);

    Task<Result<ParticipantStateDto>> RestrictParticipantAsync(Actor actor, RestrictParticipantCommand command, CancellationToken ct);

    Task<Result<ReportStateDto>> ResolveReportAsync(Actor actor, ResolveReportCommand command, CancellationToken ct);

    Task<Result<Unit>> DismissMessageFlagAsync(Actor actor, DismissMessageFlagCommand command, CancellationToken ct);

    /// <summary>Giám sát chỉ đọc các hội thoại giữa người dùng (keyset).</summary>
    Task<Result<ConversationPage>> MonitorConversationsAsync(Actor actor, MonitorConversationsQuery query, CancellationToken ct);

    /// <summary>Mở xem hội thoại không phải của mình (ghi audit "conversation.view").</summary>
    Task<Result<Unit>> WatchConversationAsync(Actor actor, WatchConversationCommand command, CancellationToken ct);

    Task<Result<MonitorCountsDto>> GetCountsAsync(Actor actor, GetAdminCountsQuery query, CancellationToken ct);
}

/// <inheritdoc cref="IAdminService" />
public sealed partial class AdminService(
    IConversationRepository conversations,
    IParticipantRepository participants,
    IMessageRepository messages,
    IModerationRepository moderation,
    IUnitOfWork unitOfWork,
    ParticipantResolver resolver,
    ConversationOpener opener,
    IMessageService messageService,
    IRealtimeNotifier notifier,
    AdminAuditWriter audit,
    IClock clock,
    IValidator<AdminStartConversationCommand> startValidator,
    IValidator<HideMessageCommand> hideValidator,
    IValidator<LockConversationCommand> lockValidator,
    IValidator<RestrictParticipantCommand> restrictValidator,
    IValidator<MonitorConversationsQuery> monitorValidator) : IAdminService
{
    /// <summary>Số tin gần nhất được quét để quyết định bỏ cờ hội thoại (DismissMessageFlag).</summary>
    public const int DismissFlagScanLimit = 200;
}
