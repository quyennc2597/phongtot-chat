using FluentValidation;
using Hdy.Service.Abstractions;
using Hdy.Service.Admin;
using Hdy.Service.Common;
using Hdy.Service.Moderation;
using Microsoft.Extensions.Logging;

namespace Hdy.Service.Messages;

/// <summary>Tin nhắn: gửi, đã đọc, phân trang, đồng bộ, chưa đọc, đang gõ.</summary>
public interface IMessageService
{
    /// <summary>Gửi tin (REST hoặc Hub). Gửi lại cùng ClientMsgId trả về tin đã có.</summary>
    Task<Result<SendMessageResult>> SendAsync(Actor actor, SendMessageCommand command, CancellationToken ct);

    Task<Result<Unit>> MarkReadAsync(Actor actor, MarkReadCommand command, CancellationToken ct);

    Task<Result<MessagePage>> GetMessagesAsync(Actor actor, GetMessagesQuery query, CancellationToken ct);

    Task<Result<SyncResult>> SyncAsync(Actor actor, SyncMessagesQuery query, CancellationToken ct);

    Task<Result<UnreadCountDto>> GetUnreadCountAsync(Actor actor, GetUnreadCountQuery query, CancellationToken ct);

    Task<Result<UnreadTotalDto>> GetUnreadCountForAsync(UnreadCountForQuery query, CancellationToken ct);

    /// <summary>Trả true nếu đã phát "typing"; false nếu bị throttle hoặc không có quyền.</summary>
    Task<Result<bool>> NotifyTypingAsync(Actor actor, NotifyTypingCommand command, CancellationToken ct);

    /// <summary>Khách mở chat từ trang phongtot.com → tin hệ thống "Khách đang xem: …". True nếu đã thêm tin (false: trùng tin cuối).</summary>
    Task<Result<bool>> NotePageViewAsync(Actor actor, NotePageViewCommand command, IEnumerable<string> allowedHosts, CancellationToken ct);
}

/// <inheritdoc cref="IMessageService" />
public sealed partial class MessageService(
    IConversationRepository conversations,
    IParticipantRepository participants,
    IMessageRepository messages,
    IAttachmentRepository attachments,
    IModerationRepository moderation,
    IUnitOfWork unitOfWork,
    PayloadNormalizer payloads,
    IRoomCatalog rooms,
    AutoModerator moderator,
    IRealtimeNotifier notifier,
    IBackgroundJobs jobs,
    IPresenceTracker presence,
    MonitorReadAuditor monitor,
    IClock clock,
    IValidator<SendMessageCommand> sendValidator,
    ILogger<MessageService> logger) : IMessageService
{
    /// <summary>Số tin tối đa mỗi trang (GET messages).</summary>
    public const int MaxLimit = 100;

    /// <summary>Số tin tối đa mỗi lần /sync.</summary>
    public const int MaxSyncMessages = 500;
}
