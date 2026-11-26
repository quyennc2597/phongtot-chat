using FluentValidation;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Participants;

namespace PhongTot.Chat.Service.Conversations;

/// <summary>
/// Mở hoặc tạo hội thoại 1-1. Người nhận chỉ định bằng <c>TargetParticipantId</c> hoặc <c>TargetUserId + TargetAppType</c>.
/// <c>TargetAppType = Admin</c> → hội thoại hỗ trợ. Có ngữ cảnh Phòng mà không có người nhận → tự tìm môi giới (khách) / chủ nhà (môi giới) của phòng từ pfr-api.
/// </summary>
public sealed record StartConversationCommand(
    long? TargetParticipantId,
    string? TargetUserId,
    AppType? TargetAppType,
    ContextType ContextType,
    string? ContextId);

public sealed class StartConversationValidator : AbstractValidator<StartConversationCommand>
{
    public StartConversationValidator()
    {
        RuleFor(x => x.ContextType).IsInEnum();
        RuleFor(x => x.ContextId).MaximumLength(64);
        RuleFor(x => x.ContextId).NotEmpty().When(x => x.ContextType != ContextType.None);
        RuleFor(x => x.TargetUserId).MaximumLength(64);
        RuleFor(x => x)
            .Must(x => x.TargetParticipantId is > 0
                || (!string.IsNullOrWhiteSpace(x.TargetUserId) && x.TargetAppType is not null)
                || x.TargetAppType == AppType.Admin
                || (x.ContextType == ContextType.Room && !string.IsNullOrWhiteSpace(x.ContextId)))
            .WithMessage("Cần chỉ định người nhận.");
    }
}

public sealed partial class ConversationService
{
    public async Task<Result<ConversationListItemDto>> StartAsync(Actor actor, StartConversationCommand command, CancellationToken ct)
    {
        var validation = await startValidator.ValidateAsync(command, ct);
        if (!validation.IsValid)
        {
            return Error.Validation("validation", validation.Errors[0].ErrorMessage);
        }

        var sender = await participants.FindByIdAsync(actor.ParticipantId, ct);
        if (sender is null)
        {
            return Error.NotFound();
        }

        Result<Conversation> opened;
        if (command.TargetAppType == AppType.Admin && command.TargetParticipantId is null)
        {
            opened = await opener.OpenSupportAsync(sender, command.ContextType, command.ContextId, ct);
        }
        else
        {
            var targetRef = await BuildTargetAsync(actor, command, ct);
            if (!targetRef.IsSuccess)
            {
                return targetRef.Error!;
            }

            var target = await resolver.ResolveAsync(targetRef.Value!, ct);
            if (!target.IsSuccess)
            {
                return target.Error!;
            }

            opened = await opener.OpenDirectAsync(sender, target.Value!, command.ContextType, command.ContextId, ct);
        }

        if (!opened.IsSuccess)
        {
            return opened.Error!;
        }

        var dto = await conversations.GetItemAsync(opened.Value!.Id, actor.ParticipantId, actor.IsAdmin, ct);
        return dto is null ? Error.NotFound() : dto;
    }

    private async Task<Result<ParticipantRef>> BuildTargetAsync(Actor actor, StartConversationCommand command, CancellationToken ct)
    {
        if (command.TargetParticipantId is > 0 || !string.IsNullOrWhiteSpace(command.TargetUserId))
        {
            return new ParticipantRef(command.TargetParticipantId, command.TargetUserId, command.TargetAppType);
        }

        // "Nhắn môi giới" từ màn chi tiết phòng: người nhận suy ra từ phòng.
        var room = await rooms.GetRoomAsync(command.ContextId!, ct);
        if (room is null)
        {
            return Error.NotFound("Không tìm thấy phòng.");
        }

        return actor.AppType switch
        {
            AppType.Customer when room.BrokerUserId is not null || room.BrokerUserName is not null => new ParticipantRef(null, room.BrokerUserId, AppType.Broker, room.BrokerUserName),
            AppType.Broker when room.HostUserId is not null || room.HostUserName is not null => new ParticipantRef(null, room.HostUserId, AppType.Host, room.HostUserName),
            _ => Error.Validation("no_room_contact", "Phòng chưa có người phụ trách để nhắn tin."),
        };
    }
}
