using FluentValidation;
using Hdy.Common.Auditing;
using Hdy.Service.Abstractions;
using Hdy.Service.Common;
using Hdy.Service.Participants;
using Microsoft.Extensions.Logging;

namespace Hdy.Service.Conversations;

/// <summary>
/// Mở hoặc tạo hội thoại 1-1. Người nhận chỉ định bằng <c>TargetParticipantId</c>, hoặc <c>TargetUserName</c> / <c>TargetUserId</c> + <c>TargetAppTypeId</c>.
/// <c>TargetAppTypeId = Admin</c> → hội thoại hỗ trợ. Có ngữ cảnh Phòng / Tòa nhà mà không có người nhận → tự tìm môi giới (khách) / chủ nhà (môi giới)
/// của phòng / tòa nhà từ pfr-api.
/// Khách nhắn môi giới: môi giới do client gửi (UserName / UserId / số điện thoại, ưu tiên) hoặc môi giới phụ trách phòng. Không có môi giới, môi giới không tồn tại /
/// không phải môi giới / bị cấm, hoặc phòng không tồn tại → mặc định mở hội thoại với Phòng Tốt Hỗ trợ (admin), giữ ngữ cảnh phòng (ADR-0029).
/// <c>InApp</c> (web đặt khi chạy trong WebView app mobile — D-051): trước khi chuyển Hỗ trợ, thử người phụ trách
/// <see cref="RoleProfile.InAppFallback"/> của phòng / tòa nhà (khách → chủ nhà). Khác biệt theo vai trò: <see cref="RoleProfiles"/>.
/// </summary>
public sealed record StartConversationCommand(
    long? TargetParticipantId,
    string? TargetUserId,
    AppType? TargetAppTypeId,
    ContextType ContextTypeId,
    string? ContextId,
    string? TargetUserName = null,
    string? TargetPhone = null,
    bool InApp = false);

public sealed class StartConversationValidator : AbstractValidator<StartConversationCommand>
{
    public StartConversationValidator()
    {
        RuleFor(x => x.ContextTypeId).IsInEnum();
        RuleFor(x => x.ContextId).MaximumLength(64);
        RuleFor(x => x.ContextId).NotEmpty().When(x => x.ContextTypeId != ContextType.None);
        RuleFor(x => x.TargetUserId).MaximumLength(64);
        RuleFor(x => x.TargetUserName).MaximumLength(AuditDefaults.UserMaxLength);
        RuleFor(x => x.TargetPhone)
            .Must(p => ChatParticipant.CanonicalPhone(p) is not null)
            .When(x => !string.IsNullOrWhiteSpace(x.TargetPhone))
            .WithMessage("Số điện thoại người nhận không hợp lệ.");
        RuleFor(x => x.TargetPhone).MaximumLength(20);
        RuleFor(x => x)
            .Must(x => x.TargetParticipantId is > 0
                || ((!string.IsNullOrWhiteSpace(x.TargetUserId) || !string.IsNullOrWhiteSpace(x.TargetUserName)) && x.TargetAppTypeId is not null)
                || !string.IsNullOrWhiteSpace(x.TargetPhone)
                || x.TargetAppTypeId == AppType.Admin
                || (x.ContextTypeId is (ContextType.Room or ContextType.Building) && !string.IsNullOrWhiteSpace(x.ContextId)))
            .WithMessage("Cần chỉ định người nhận.");
    }
}

public sealed partial class ConversationService
{
    public async Task<Result<ConversationListItemDto>> StartAsync(Actor actor, StartConversationCommand command, CancellationToken ct)
    {
        var profile = actor.Profile;

        // Vai trò có người nhận mặc định (RoleProfile.DefaultTarget) → client không cần gửi targetAppTypeId.
        if (command.TargetAppTypeId is null && command.TargetParticipantId is null && profile?.DefaultTarget is { } implied
            && (!string.IsNullOrWhiteSpace(command.TargetUserId) || !string.IsNullOrWhiteSpace(command.TargetUserName) || !string.IsNullOrWhiteSpace(command.TargetPhone)))
        {
            command = command with { TargetAppTypeId = implied };
        }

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
            // Vai trò có FallbackToSupport (khách): người nhận mặc định không có / không hợp lệ → dự phòng (chủ nhà trong app, rồi
            // Phòng Tốt Hỗ trợ) — không bị bỏ lại (ADR-0024, ADR-0029, D-051).
            // Client chỉ định người nhận đúng vai trò InAppFallback (khách → chủ nhà theo targetUserName, D-055) — từ D-058 ở cả web
            // lẫn app: chủ nhà đó sai / không nhắn được thì cũng chuyển Hỗ trợ như môi giới; tài khoản phải có vai trò đó (resolver kiểm tra).
            var explicitFallbackRole = profile?.InAppFallback is { } fallbackRole
                && command.TargetAppTypeId == fallbackRole;
            var canFallback = profile is { FallbackToSupport: true }
                && command.TargetParticipantId is null
                && (command.TargetAppTypeId is null || command.TargetAppTypeId == profile.DefaultTarget || explicitFallbackRole);

            var targetRef = await BuildTargetAsync(actor, command, ct);
            Result<ChatParticipant> target = Error.NotFound("Phòng chưa có người phụ trách.");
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
                opened = await opener.OpenDirectAsync(sender, target.Value!, command.ContextTypeId, command.ContextId, inAppFallback: explicitFallbackRole, ct);
                if (!opened.IsSuccess && canFallback && string.Equals(opened.Error!.Code, "target_unavailable", StringComparison.Ordinal))
                {
                    LogCustomerFallback(logger, TargetKind(command), opened.Error!.Code, opened.Error.Message);
                    opened = await OpenFallbackAsync(sender, profile!, command, ct);
                }
            }
            else if (canFallback)
            {
                // Không lộ UserName / SĐT vào log: chỉ ghi loại định danh + mã lỗi để tra vì sao khách bị chuyển sang Hỗ trợ.
                LogCustomerFallback(logger, TargetKind(command), target.Error!.Code, target.Error.Message);
                opened = await OpenFallbackAsync(sender, profile!, command, ct);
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

        var dto = await conversations.GetItemAsync(opened.Value!.Id, actor.ParticipantId, actor.IsAdmin, actor.SeesFullPhone, ct);
        return dto is null ? Error.NotFound() : dto;
    }

    /// <summary>
    /// Không nhắn được người nhận mặc định. Thứ tự dự phòng (server tự tra từ phòng, KHÔNG tin người nhận client gửi):
    /// 1. người phụ trách <see cref="RoleProfile.RoomContact"/> thật của phòng / tòa nhà (môi giới) — client gửi môi giới sai /
    ///    giả KHÔNG vòng qua được môi giới của phòng;
    /// 2. chỉ khi phòng thật sự không có môi giới nhắn được và đang trong app (D-051) → <see cref="RoleProfile.InAppFallback"/> (chủ nhà);
    /// 3. còn lại → Phòng Tốt Hỗ trợ (ADR-0029).
    /// </summary>
    private async Task<Result<Conversation>> OpenFallbackAsync(ChatParticipant sender, RoleProfile profile, StartConversationCommand command, CancellationToken ct)
    {
        var hasContext = command.ContextTypeId is ContextType.Room or ContextType.Building && !string.IsNullOrWhiteSpace(command.ContextId);
        var room = hasContext ? await GetContextRoomAsync(command, ct) : null;

        if (profile.RoomContact is { } roomRole && ContactOf(room, roomRole) is { } roomContactRef)
        {
            var roomContact = await resolver.ResolveAsync(roomContactRef, ct);
            if (roomContact.IsSuccess)
            {
                var viaRoom = await opener.OpenDirectAsync(sender, roomContact.Value!, command.ContextTypeId, command.ContextId, inAppFallback: false, ct);
                if (viaRoom.IsSuccess)
                {
                    return viaRoom;
                }
            }
        }

        if (profile.InAppFallback is { } role)
        {
            var skipped = await TryInAppFallbackAsync(sender, role, room, hasContext, command, ct);
            if (skipped.Opened is { } opened)
            {
                LogInAppFallback(logger, role);
                return opened;
            }

            LogInAppFallbackSkipped(logger, role, skipped.Reason!);
        }

        return await opener.OpenSupportAsync(sender, command.ContextTypeId, command.ContextId, ct);
    }

    /// <summary>Thử nhắn người phụ trách <paramref name="role"/> của phòng (D-051). Không được → lý do (không chứa dữ liệu cá nhân) để ghi log.</summary>
    private async Task<(Result<Conversation>? Opened, string? Reason)> TryInAppFallbackAsync(
        ChatParticipant sender, AppType role, RoomInfo? room, bool hasContext, StartConversationCommand command, CancellationToken ct)
    {
        if (!command.InApp)
        {
            return (null, "không chạy trong app (inApp=false)");
        }

        if (!hasContext)
        {
            return (null, "không có roomId / buildingId");
        }

        if (room is null)
        {
            return (null, "pfr-api không trả thông tin phòng");
        }

        if (ContactOf(room, role) is not { } contactRef)
        {
            return (null, "phòng không có người phụ trách vai trò này");
        }

        var contact = await resolver.ResolveAsync(contactRef, ct);
        if (!contact.IsSuccess)
        {
            return (null, $"không tra được tài khoản ({contact.Error!.Code}: {contact.Error.Message})");
        }

        var opened = await opener.OpenDirectAsync(sender, contact.Value!, command.ContextTypeId, command.ContextId, inAppFallback: true, ct);
        return opened.IsSuccess ? (opened, null) : (null, $"không mở được hội thoại ({opened.Error!.Code}: {opened.Error.Message})");
    }

    [LoggerMessage(EventId = 3103, Level = LogLevel.Warning, Message = "Không chuyển được sang người phụ trách vai trò {Role} của phòng: {Reason} → Phòng Tốt Hỗ trợ")]
    private static partial void LogInAppFallbackSkipped(ILogger logger, AppType role, string reason);

    private async Task<RoomInfo?> GetContextRoomAsync(StartConversationCommand command, CancellationToken ct) =>
        command.ContextTypeId == ContextType.Building
            ? await rooms.GetBuildingAsync(command.ContextId!, ct)
            : await rooms.GetRoomAsync(command.ContextId!, ct);

    /// <summary>Người phụ trách vai trò <paramref name="role"/> của phòng / tòa nhà (pfr-api), null nếu phòng không có.</summary>
    private static ParticipantRef? ContactOf(RoomInfo? room, AppType role) => (room, role) switch
    {
        ({ } r, AppType.Broker) when r.BrokerUserId is not null || r.BrokerUserName is not null => new ParticipantRef(null, r.BrokerUserId, AppType.Broker, r.BrokerUserName),
        ({ } r, AppType.Host) when r.HostUserId is not null || r.HostUserName is not null => new ParticipantRef(null, r.HostUserId, AppType.Host, r.HostUserName),
        _ => null,
    };

    [LoggerMessage(EventId = 3102, Level = LogLevel.Information, Message = "Trong app không có người nhận mặc định phù hợp → nhắn người phụ trách vai trò {Role} của phòng / tòa nhà")]
    private static partial void LogInAppFallback(ILogger logger, AppType role);

    private static string TargetKind(StartConversationCommand c) => c switch
    {
        _ when !string.IsNullOrWhiteSpace(c.TargetUserId) => "userId",
        _ when !string.IsNullOrWhiteSpace(c.TargetUserName) => "userName",
        _ when !string.IsNullOrWhiteSpace(c.TargetPhone) => "phone",
        _ => "context",
    };

    [LoggerMessage(EventId = 3101, Level = LogLevel.Warning, Message = "Khách nhắn môi giới (theo {TargetKind}) không mở được ({Code}: {Reason}) → chuyển chủ nhà (trong app) hoặc Phòng Tốt Hỗ trợ")]
    private static partial void LogCustomerFallback(ILogger logger, string targetKind, string code, string reason);

    /// <summary>Người nhận; <c>null</c> = phòng chưa có người phụ trách, vai trò có dự phòng (→ chủ nhà trong app / hỗ trợ).</summary>
    private async Task<Result<ParticipantRef?>> BuildTargetAsync(Actor actor, StartConversationCommand command, CancellationToken ct)
    {
        if (command.TargetParticipantId is > 0 || !string.IsNullOrWhiteSpace(command.TargetUserId) || !string.IsNullOrWhiteSpace(command.TargetUserName))
        {
            // UserName → server hỏi pfr-api lấy UserId + kiểm tra vai trò (ParticipantResolver); client không gửi tên / ảnh.
            return new ParticipantRef(command.TargetParticipantId, command.TargetUserId, command.TargetAppTypeId, command.TargetUserName?.Trim());
        }

        if (!string.IsNullOrWhiteSpace(command.TargetPhone))
        {
            // Số điện thoại môi giới do app gửi (nút "Nhắn môi giới"): server tra pfr-api ra đúng MỘT tài khoản có vai trò đó.
            // Không thấy / trùng nhiều tài khoản → lỗi → khách được chuyển sang Phòng Tốt Hỗ trợ (StartAsync).
            var appType = command.TargetAppTypeId ?? actor.Profile?.DefaultTarget;
            if (appType is null or AppType.Admin)
            {
                return Error.Validation("invalid_target", "Cần targetAppTypeId khi chỉ định người nhận bằng số điện thoại.");
            }

            return new ParticipantRef(null, null, appType, Phone: command.TargetPhone.Trim());
        }

        // "Nhắn môi giới" từ màn chi tiết phòng / trang tòa nhà: người nhận = người phụ trách RoleProfile.RoomContact của phòng (pfr-api).
        var room = await GetContextRoomAsync(command, ct);
        if (room is null)
        {
            return Error.NotFound(command.ContextTypeId == ContextType.Building ? "Không tìm thấy tòa nhà." : "Không tìm thấy phòng.");
        }

        var profile = actor.Profile;
        if (profile?.RoomContact is { } role && ContactOf(room, role) is { } contact)
        {
            return contact;
        }

        // Phòng chưa có người phụ trách: vai trò có dự phòng (khách) → null (StartAsync chuyển dự phòng); còn lại báo lỗi.
        return profile is { FallbackToSupport: true }
            ? Result<ParticipantRef?>.Ok(null)
            : Error.Validation("no_room_contact", "Phòng chưa có người phụ trách để nhắn tin.");
    }
}
