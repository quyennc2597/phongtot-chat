using FluentValidation;
using Hdy.Common.Auditing;
using Hdy.Service.Common;
using Hdy.Service.Participants;

namespace Hdy.Service.Conversations;

/// <summary>
/// Mở hoặc tạo hội thoại 1-1. Người nhận chỉ định bằng <c>TargetParticipantId</c>, hoặc <c>TargetUserName</c> / <c>TargetUserId</c> + <c>TargetAppTypeId</c>.
/// <c>TargetAppTypeId = Admin</c> → hội thoại hỗ trợ. Có ngữ cảnh Phòng / Tòa nhà mà không có người nhận → tự tìm môi giới (khách) / chủ nhà (môi giới)
/// của phòng / tòa nhà từ pfr-api.
/// Khách nhắn môi giới: môi giới do client gửi (UserName / UserId, ưu tiên) hoặc môi giới phụ trách phòng. Không có môi giới, môi giới không tồn tại /
/// không phải môi giới / bị cấm, hoặc phòng không tồn tại → mặc định mở hội thoại với Phòng Tốt Hỗ trợ (admin), giữ ngữ cảnh phòng (ADR-0029).
/// </summary>
public sealed record StartConversationCommand(
    long? TargetParticipantId,
    string? TargetUserId,
    AppType? TargetAppTypeId,
    ContextType ContextTypeId,
    string? ContextId,
    string? TargetUserName = null);

public sealed class StartConversationValidator : AbstractValidator<StartConversationCommand>
{
    public StartConversationValidator()
    {
        RuleFor(x => x.ContextTypeId).IsInEnum();
        RuleFor(x => x.ContextId).MaximumLength(64);
        RuleFor(x => x.ContextId).NotEmpty().When(x => x.ContextTypeId != ContextType.None);
        RuleFor(x => x.TargetUserId).MaximumLength(64);
        RuleFor(x => x.TargetUserName).MaximumLength(AuditDefaults.UserMaxLength);
        RuleFor(x => x)
            .Must(x => x.TargetParticipantId is > 0
                || ((!string.IsNullOrWhiteSpace(x.TargetUserId) || !string.IsNullOrWhiteSpace(x.TargetUserName)) && x.TargetAppTypeId is not null)
                || x.TargetAppTypeId == AppType.Admin
                || (x.ContextTypeId is (ContextType.Room or ContextType.Building) && !string.IsNullOrWhiteSpace(x.ContextId)))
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
            // Khách tìm môi giới (client gửi môi giới, hoặc suy ra từ phòng) mà không có / không hợp lệ → Phòng Tốt Hỗ trợ (admin) tiếp nhận,
            // khách không bị bỏ lại (ADR-0024, ADR-0029).
            var customerToBroker = actor.AppTypeId == AppType.Customer
                && command.TargetParticipantId is null
                && command.TargetAppTypeId is null or AppType.Broker;

            var targetRef = await BuildTargetAsync(actor, command, ct);
            Result<ChatParticipant> target = Error.NotFound("Phòng chưa có môi giới.");
            if (!targetRef.IsSuccess)
            {
                target = targetRef.Error!;
            }
            else if (targetRef.Value is { } r)
            {
                target = await resolver.ResolveAsync(r, ct);
            }

            if (target.IsSuccess)
            {
                opened = await opener.OpenDirectAsync(sender, target.Value!, command.ContextTypeId, command.ContextId, ct);
                if (!opened.IsSuccess && customerToBroker && string.Equals(opened.Error!.Code, "target_unavailable", StringComparison.Ordinal))
                {
                    opened = await opener.OpenSupportAsync(sender, command.ContextTypeId, command.ContextId, ct);
                }
            }
            else if (customerToBroker)
            {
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
        if (command.TargetParticipantId is > 0 || !string.IsNullOrWhiteSpace(command.TargetUserId) || !string.IsNullOrWhiteSpace(command.TargetUserName))
        {
            // UserName → server hỏi pfr-api lấy UserId + kiểm tra vai trò (ParticipantResolver); client không gửi tên / ảnh.
            return new ParticipantRef(command.TargetParticipantId, command.TargetUserId, command.TargetAppTypeId, command.TargetUserName?.Trim());
        }

        // "Nhắn môi giới" từ màn chi tiết phòng / trang tòa nhà: người nhận suy ra từ phòng / tòa nhà (pfr-api).
        var isBuilding = command.ContextTypeId == ContextType.Building;
        var room = isBuilding
            ? await rooms.GetBuildingAsync(command.ContextId!, ct)
            : await rooms.GetRoomAsync(command.ContextId!, ct);
        if (room is null)
        {
            return Error.NotFound(isBuilding ? "Không tìm thấy tòa nhà." : "Không tìm thấy phòng.");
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
