using FluentValidation;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.Service.Templates;

/// <summary>
/// Tin soạn sẵn của người dùng chat (web / WebView) — ADR-0025:
/// <list type="bullet">
/// <item>Câu hỏi gợi ý (<see cref="TemplateKind.QuickQuestion"/>) do admin đặt cho vai trò của người đang chat — chỉ đọc.</item>
/// <item>Mẫu tin cá nhân (<see cref="TemplateKind.Personal"/>) — MÔI GIỚI / CHỦ NHÀ tự tạo, sửa, xoá; chỉ người tạo thấy.</item>
/// <item>Lời chào (<see cref="TemplateKind.Greeting"/>): môi giới / chủ nhà đặt lời chào riêng; admin đặt lời chào mặc định.
/// Người mở hội thoại thấy lời chào của bên kia ở đầu cuộc trò chuyện (không lưu thành tin, không tính chưa đọc).</item>
/// </list>
/// </summary>
public interface IMyTemplateService
{
    Task<Result<MyTemplatesDto>> GetAsync(Actor actor, CancellationToken ct);

    /// <summary>Tạo (Id = null) hoặc sửa mẫu tin cá nhân của chính mình.</summary>
    Task<Result<MessageTemplateDto>> SaveAsync(Actor actor, SaveMyTemplateCommand command, CancellationToken ct);

    Task<Result<Unit>> DeleteAsync(Actor actor, int id, CancellationToken ct);

    /// <summary>Đặt lời chào riêng (rỗng = bỏ, dùng lời chào mặc định của admin).</summary>
    Task<Result<Unit>> SaveGreetingAsync(Actor actor, string? text, CancellationToken ct);

    /// <summary>Lời chào của "bên kia" trong hội thoại: lời chào riêng → mặc định admin đặt cho vai trò đó. Text null = không có.</summary>
    Task<Result<ConversationGreetingDto>> GetConversationGreetingAsync(Actor actor, Guid conversationId, CancellationToken ct);
}

/// <param name="QuickQuestions">Câu hỏi gợi ý (chip bấm là gửi).</param>
/// <param name="Templates">Mẫu tin cá nhân (bấm để chèn vào ô soạn).</param>
/// <param name="CanManage">true → được tạo / sửa mẫu tin cá nhân và lời chào (môi giới, chủ nhà).</param>
/// <param name="Greeting">Lời chào riêng đang đặt (null = dùng mặc định của admin).</param>
public sealed record MyTemplatesDto(IReadOnlyList<string> QuickQuestions, IReadOnlyList<MessageTemplateDto> Templates, bool CanManage, string? Greeting = null);

public sealed record SaveMyTemplateCommand(int? Id, string Title, string Body, int SortOrder = 0);

/// <param name="Text">Lời chào (đã thay <c>{ten}</c> bằng tên người xem); null = không có lời chào.</param>
/// <param name="SenderName">Tên bên chào (môi giới / "Phòng Tốt Hỗ trợ").</param>
public sealed record ConversationGreetingDto(string? Text, string? SenderName);

public sealed class SaveMyTemplateValidator : AbstractValidator<SaveMyTemplateCommand>
{
    public SaveMyTemplateValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("Nhập tên mẫu tin.").MaximumLength(60);
        RuleFor(x => x.Body).NotEmpty().WithMessage("Nhập nội dung mẫu tin.").MaximumLength(2000);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10_000);
    }
}

/// <inheritdoc cref="IMyTemplateService" />
public sealed class MyTemplateService(
    IAdminRepository templates,
    IConversationRepository conversations,
    IParticipantRepository participants,
    IUnitOfWork unitOfWork,
    IValidator<SaveMyTemplateCommand> validator) : IMyTemplateService
{
    /// <summary>Tối đa mẫu tin cá nhân mỗi người.</summary>
    public const int MaxPersonalTemplates = 50;

    public const int MaxGreetingLength = 500;

    private static bool CanManage(Actor actor) => actor.AppTypeId is AppType.Broker or AppType.Host;

    public async Task<Result<MyTemplatesDto>> GetAsync(Actor actor, CancellationToken ct)
    {
        IReadOnlyList<string> quick = [];
        if (actor.AppTypeId != AppType.Admin)
        {
            var rows = await templates.GetTemplatesAsync([TemplateKind.QuickQuestion], actor.AppTypeId, includeInactive: false, ct);
            quick = rows.Select(t => t.Body).ToList();
        }

        if (!CanManage(actor))
        {
            return new MyTemplatesDto(quick, [], false);
        }

        var personal = await templates.GetPersonalTemplatesAsync(actor.ParticipantId, ct);
        var greeting = await templates.FindPersonalGreetingAsync(actor.ParticipantId, ct);
        return new MyTemplatesDto(quick, personal, true, greeting?.Body);
    }

    public async Task<Result<MessageTemplateDto>> SaveAsync(Actor actor, SaveMyTemplateCommand command, CancellationToken ct)
    {
        if (!CanManage(actor))
        {
            return Error.Forbidden("templates_not_allowed", "Chỉ môi giới và chủ nhà được tạo mẫu tin riêng.");
        }

        if (await validator.CheckAsync(command, ct) is { } invalid)
        {
            return invalid;
        }

        MessageTemplate template;
        if (command.Id is { } id)
        {
            var existing = await templates.FindTemplateAsync(id, ct);
            if (!IsMine(existing, actor, TemplateKind.Personal))
            {
                return Error.NotFound("Không tìm thấy mẫu tin.");
            }

            existing!.Update(command.Title, command.Body, null, true, command.SortOrder);
            template = existing;
        }
        else
        {
            var count = await templates.CountPersonalTemplatesAsync(actor.ParticipantId, ct);
            if (count >= MaxPersonalTemplates)
            {
                return Error.Validation("templates_limit", $"Tối đa {MaxPersonalTemplates} mẫu tin.");
            }

            template = MessageTemplate.CreatePersonal(actor.ParticipantId, command.Title, command.Body, command.SortOrder == 0 ? count + 1 : command.SortOrder);
            templates.AddTemplate(template);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return new MessageTemplateDto(template.Id, template.Title, template.Body, null, template.IsActive, template.SortOrder, template.TypeId);
    }

    public async Task<Result<Unit>> DeleteAsync(Actor actor, int id, CancellationToken ct)
    {
        var existing = await templates.FindTemplateAsync(id, ct);
        if (!IsMine(existing, actor, TemplateKind.Personal))
        {
            return Error.NotFound("Không tìm thấy mẫu tin.");
        }

        templates.RemoveTemplate(existing!);
        await unitOfWork.SaveChangesAsync(ct);
        return Unit.Value;
    }

    public async Task<Result<Unit>> SaveGreetingAsync(Actor actor, string? text, CancellationToken ct)
    {
        if (!CanManage(actor))
        {
            return Error.Forbidden("templates_not_allowed", "Chỉ môi giới và chủ nhà được đặt lời chào riêng.");
        }

        var body = text?.Trim() ?? string.Empty;
        if (body.Length > MaxGreetingLength)
        {
            return Error.Validation("validation", $"Lời chào tối đa {MaxGreetingLength} ký tự.");
        }

        var existing = await templates.FindPersonalGreetingAsync(actor.ParticipantId, ct);
        if (body.Length == 0)
        {
            if (existing is not null)
            {
                templates.RemoveTemplate(existing);
            }
        }
        else if (existing is null)
        {
            templates.AddTemplate(MessageTemplate.CreatePersonal(actor.ParticipantId, "Lời chào", body, 0, TemplateKind.Greeting));
        }
        else
        {
            existing.Update("Lời chào", body, null, true, 0);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Unit.Value;
    }

    public async Task<Result<ConversationGreetingDto>> GetConversationGreetingAsync(Actor actor, Guid conversationId, CancellationToken ct)
    {
        var conversation = await conversations.GetByIdAsync(conversationId, ct);
        if (conversation is null || !ChatPolicy.CanRead(actor, conversation))
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        // Admin xem / giám sát: không chào.
        if (actor.AppTypeId == AppType.Admin)
        {
            return new ConversationGreetingDto(null, null);
        }

        string? text;
        string? sender;
        if (conversation.TypeId == ConversationType.Support)
        {
            text = await DefaultGreetingAsync(AppType.Admin, ct);
            sender = SupportIdentity.DisplayName;
        }
        else
        {
            var otherId = conversation.Members.Select(m => m.ParticipantId).FirstOrDefault(id => id != actor.ParticipantId);
            var other = otherId > 0 ? await participants.FindByIdAsync(otherId, ct) : null;
            if (other is null)
            {
                return new ConversationGreetingDto(null, null);
            }

            text = (await templates.FindPersonalGreetingAsync(other.Id, ct))?.Body ?? await DefaultGreetingAsync(other.AppTypeId, ct);
            sender = other.DisplayName;
        }

        return new ConversationGreetingDto(text?.Replace("{ten}", actor.DisplayName, StringComparison.OrdinalIgnoreCase), sender);
    }

    /// <summary>Lời chào mặc định admin đặt cho bên chào (đúng vai trò trước, "mọi vai trò" sau).</summary>
    private async Task<string?> DefaultGreetingAsync(AppType greeter, CancellationToken ct)
    {
        var rows = await templates.GetTemplatesAsync([TemplateKind.Greeting], greeter, includeInactive: false, ct);
        return (rows.FirstOrDefault(t => t.TargetAppTypeId == greeter) ?? rows.FirstOrDefault(t => t.TargetAppTypeId is null))?.Body;
    }

    private static bool IsMine(MessageTemplate? template, Actor actor, TemplateKind kind) =>
        template is not null && template.TypeId == kind && template.OwnerParticipantId == actor.ParticipantId;
}
