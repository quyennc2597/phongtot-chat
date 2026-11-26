using FluentValidation;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Devices;

/// <summary>Đăng ký / làm mới token FCM. Token đã thuộc người khác (đăng nhập lại trên cùng máy) được chuyển chủ.</summary>
public sealed record RegisterDeviceCommand(DevicePlatform Platform, string Token, string? AppVersion);

/// <summary>Huỷ token khi đăng xuất. Chỉ xoá được token của chính mình.</summary>
public sealed record UnregisterDeviceCommand(string Token);

public sealed record DeviceRegistrationDto(long DeviceId, DevicePlatform Platform);

public sealed class RegisterDeviceValidator : AbstractValidator<RegisterDeviceCommand>
{
    public RegisterDeviceValidator()
    {
        RuleFor(x => x.Platform).IsInEnum();
        RuleFor(x => x.Token).NotEmpty().MaximumLength(400);
        RuleFor(x => x.AppVersion).MaximumLength(50);
    }
}

public sealed partial class DeviceService
{
    public async Task<Result<DeviceRegistrationDto>> RegisterAsync(Actor actor, RegisterDeviceCommand command, CancellationToken ct)
    {
        if (await registerValidator.CheckAsync(command, ct) is { } invalid)
        {
            return invalid;
        }

        var token = command.Token.Trim();
        var device = await devices.FindByTokenAsync(token, ct);
        if (device is null)
        {
            device = DeviceToken.Create(actor.ParticipantId, command.Platform, token, command.AppVersion, clock.UtcNow);
            devices.Add(device);
            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                return new DeviceRegistrationDto(device.Id, device.Platform);
            }
            catch (UniqueConstraintViolationException)
            {
                unitOfWork.ClearTracking();
                device = await devices.FindByTokenAsync(token, ct);
                if (device is null)
                {
                    return Error.Conflict("conflict", "Vui lòng thử lại.");
                }
            }
        }

        device.Refresh(actor.ParticipantId, command.Platform, command.AppVersion, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return new DeviceRegistrationDto(device.Id, device.Platform);
    }

    public async Task<Result<Unit>> UnregisterAsync(Actor actor, UnregisterDeviceCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.Token) || command.Token.Length > 400)
        {
            return Error.Validation("validation", "Token không hợp lệ.");
        }

        var device = await devices.FindByTokenAsync(command.Token.Trim(), ct);
        if (device is not null && device.ParticipantId == actor.ParticipantId)
        {
            devices.Remove(device);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Unit.Value;
    }
}
