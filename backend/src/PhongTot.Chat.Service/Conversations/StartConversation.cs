using FluentValidation;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Participants;

namespace PhongTot.Chat.Service.Conversations;

/// <summary>
/// Mở hoặc tạo hội thoại 1-1. Người nhận chỉ định bằng <c>TargetParticipantId</c> hoặc <c>TargetUserId + TargetAppTypeId</c>.
/// <c>TargetAppTypeId = Admin</c> → hội thoại hỗ trợ. Có ngữ cảnh Phòng mà không có người nhận → tự tìm môi giới (khách) / chủ nhà (môi giới) của phòng từ pfr-api.
/// Khách nhắn theo phòng mà phòng CHƯA có môi giới (hoặc không tìm thấy môi giới) → mặc định mở hội thoại với Phòng Tốt Hỗ trợ, giữ ngữ cảnh phòng.
/// </summary>
public sealed record StartConversationCommand(
    long? TargetParticipantId,
    string? TargetUserId,
    AppType? TargetAppTypeId,
    ContextType ContextTypeId,
    string? ContextId);

public sealed class StartConversationValidator : AbstractValidator<StartConversationCommand>
{
    public StartConversationValidator()
    {
        RuleFor(x => x.ContextTypeId).IsInEnum();
        RuleFor(x => x.ContextId).MaximumLength(64);
        RuleFor(x => x.ContextId).NotEmpty().When(x => x.ContextTypeId != ContextType.None);
        RuleFor(x => x.TargetUserId).MaximumLength(64);
        RuleFor(x => x)
            .Must(x => x.TargetParticipantId is > 0
                || (!string.IsNullOrWhiteSpace(x.TargetUserId) && x.TargetAppTypeId is not null)
                || x.TargetAppTypeId == AppType.Admin
                || (x.ContextTypeId == ContextType.Room && !string.IsNullOrWhiteSpace(x.ContextId)))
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
        if (command.TargetAppTypeId == AppType.Admin && command.TargetParticipantId is null)
        {
            opened = await opener.OpenSupportAsync(sender, command.ContextTypeId, command.ContextId, ct);
        }
        else
        {
            var targetRef = await BuildTargetAsync(actor, command, ct);
            if (!targetRef.IsSuccess)
            {
                return targetRef.Error!;
            }

            var fromRoom = command.TargetParticipantId is null && string.IsNullOrWhiteSpace(command.TargetUserId);
            var target = targetRef.Value is { } r ? await resolver.ResolveAsync(r, ct) : Error.NotFound("Phòng chưa có môi giới.");
            if (target.IsSuccess)
            {
                opened = await opener.OpenDirectAsync(sender, target.Value!, command.ContextTypeId, command.ContextId, ct);
            }
            else if (fromRoom && actor.AppTypeId == AppType.Customer)
            {
                // Không có môi giới để nhắn → Phòng Tốt Hỗ trợ tiếp nhận (khách không bị bỏ lại).
                opened = await opener.OpenSupportAsync(sender, command.ContextTypeId, command.ContextId, ct);
            }
            else
            {
                return target.Error!;
            }
        }

        if (!opened.IsSuccess)
        {
            return opened.Error!;
        }

        var dto = await conversations.GetItemAsync(opened.Value!.Id, actor.ParticipantId, actor.IsAdmin, ct);
        return dto is null ? Error.NotFound() : dto;
    }

    /// <summary>Người nhận; <c>null</c> = khách nhắn phòng chưa có môi giới (→ hỗ trợ).</summary>
    private async Task<Result<ParticipantRef?>> BuildTargetAsync(Actor actor, StartConversationCommand command, CancellationToken ct)
    {
        if (command.TargetParticipantId is > 0 || !string.IsNullOrWhiteSpace(command.TargetUserId))
        {
            return new ParticipantRef(command.TargetParticipantId, command.TargetUserId, command.TargetAppTypeId);
        }

        // "Nhắn môi giới" từ màn chi tiết phòng: người nhận suy ra từ phòng.
        var room = await rooms.GetRoomAsync(command.ContextId!, ct);
        if (room is null)
        {
            return Error.NotFound("Không tìm thấy phòng.");
        }

        return actor.AppTypeId switch
        {
            AppType.Customer when room.BrokerUserId is not null || room.BrokerUserName is not null => new ParticipantRef(null, room.BrokerUserId, AppType.Broker, room.BrokerUserName),
            AppType.Customer => Result<ParticipantRef?>.Ok(null),
            AppType.Broker when room.HostUserId is not null || room.HostUserName is not null => new ParticipantRef(null, room.HostUserId, AppType.Host, room.HostUserName),
            _ => Error.Validation("no_room_contact", "Phòng chưa có người phụ trách để nhắn tin."),
        };
    }
}
