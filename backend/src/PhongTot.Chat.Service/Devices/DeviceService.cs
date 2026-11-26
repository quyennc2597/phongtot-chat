using FluentValidation;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Devices;

/// <summary>Đăng ký / huỷ token FCM của thiết bị.</summary>
public interface IDeviceService
{
    Task<Result<DeviceRegistrationDto>> RegisterAsync(Actor actor, RegisterDeviceCommand command, CancellationToken ct);

    Task<Result<Unit>> UnregisterAsync(Actor actor, UnregisterDeviceCommand command, CancellationToken ct);
}

/// <inheritdoc cref="IDeviceService" />
public sealed partial class DeviceService(
    IDeviceRepository devices,
    IUnitOfWork unitOfWork,
    IClock clock,
    IValidator<RegisterDeviceCommand> registerValidator) : IDeviceService;
