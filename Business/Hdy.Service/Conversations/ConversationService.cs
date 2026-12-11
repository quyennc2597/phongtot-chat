using FluentValidation;
using Hdy.Service.Abstractions;
using Hdy.Service.Admin;
using Hdy.Service.Common;
using Hdy.Service.Participants;
using Microsoft.Extensions.Logging;

namespace Hdy.Service.Conversations;

/// <summary>Hội thoại: mở / tạo, danh sách của tôi, chi tiết.</summary>
public interface IConversationService
{
    /// <summary>Mở hoặc tạo hội thoại 1-1 / hỗ trợ.</summary>
    Task<Result<ConversationListItemDto>> StartAsync(Actor actor, StartConversationCommand command, CancellationToken ct);

    /// <summary>Danh sách hội thoại của tôi (keyset). Admin: "Hộp thư của tôi".</summary>
    Task<Result<ConversationPage>> GetMyAsync(Actor actor, GetMyConversationsQuery query, CancellationToken ct);

    /// <summary>Chi tiết hội thoại + trạng thái đọc + canSend.</summary>
    Task<Result<ConversationDetailDto>> GetAsync(Actor actor, GetConversationQuery query, CancellationToken ct);

    /// <summary>Thông tin phòng / tòa nhà của hội thoại, lấy từ pfr-api (cột "Phòng đang trao đổi").</summary>
    Task<Result<ConversationRoomDto>> GetRoomAsync(Actor actor, GetConversationRoomQuery query, CancellationToken ct);

    /// <summary>Id các hội thoại mà actor là thành viên (Hub join group khi kết nối).</summary>
    Task<IReadOnlyList<Guid>> GetMyConversationIdsAsync(Actor actor, CancellationToken ct);
}

/// <inheritdoc cref="IConversationService" />
public sealed partial class ConversationService(
    IConversationRepository conversations,
    IParticipantRepository participants,
    IModerationRepository moderation,
    IRoomCatalog rooms,
    ParticipantResolver resolver,
    ConversationOpener opener,
    IPresenceTracker presence,
    MonitorReadAuditor monitor,
    IValidator<StartConversationCommand> startValidator,
    IValidator<GetMyConversationsQuery> listValidator,
    ILogger<ConversationService> logger) : IConversationService
{
    public Task<IReadOnlyList<Guid>> GetMyConversationIdsAsync(Actor actor, CancellationToken ct) =>
        conversations.GetIdsByParticipantAsync(actor.ParticipantId, ct);
}
