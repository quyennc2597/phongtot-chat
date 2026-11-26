using FluentValidation;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Moderation;

/// <summary>Báo cáo tin nhắn, chặn / bỏ chặn người dùng.</summary>
public interface IModerationService
{
    Task<Result<ReportMessageResult>> ReportAsync(Actor actor, ReportMessageCommand command, CancellationToken ct);

    Task<Result<BlockStateDto>> BlockAsync(Actor actor, BlockUserCommand command, CancellationToken ct);

    Task<Result<BlockStateDto>> UnblockAsync(Actor actor, UnblockUserCommand command, CancellationToken ct);
}

/// <inheritdoc cref="IModerationService" />
public sealed partial class ModerationService(
    IMessageRepository messages,
    IConversationRepository conversations,
    IParticipantRepository participants,
    IModerationRepository moderation,
    IUnitOfWork unitOfWork,
    IClock clock,
    IValidator<ReportMessageCommand> reportValidator) : IModerationService;
