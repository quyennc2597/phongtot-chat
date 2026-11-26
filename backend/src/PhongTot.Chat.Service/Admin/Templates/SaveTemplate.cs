using System.Globalization;
using FluentValidation;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin.Templates;

/// <summary>(Admin) Tạo (Id = null, POST) hoặc sửa (PUT) mẫu tin.</summary>
public sealed record SaveTemplateCommand(int? Id, string Title, string Body, AppType? TargetAppType, bool IsActive = true, int SortOrder = 0);

public sealed class SaveTemplateValidator : AbstractValidator<SaveTemplateCommand>
{
    public SaveTemplateValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.TargetAppType).Must(t => t is null or AppType.Customer or AppType.Broker or AppType.Host)
            .WithMessage("Loại người nhận không hợp lệ.");
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10_000);
    }
}

public sealed partial class TemplateService
{
    public async Task<Result<MessageTemplateDto>> SaveAsync(Actor actor, SaveTemplateCommand command, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        if (await saveValidator.CheckAsync(command, ct) is { } invalid)
        {
            return invalid;
        }

        MessageTemplate template;
        if (command.Id is { } id)
        {
            var existing = await adminRepository.FindTemplateAsync(id, ct);
            if (existing is null)
            {
                return Error.NotFound("Không tìm thấy mẫu tin.");
            }

            existing.Update(command.Title, command.Body, command.TargetAppType, command.IsActive, command.SortOrder);
            template = existing;
        }
        else
        {
            template = MessageTemplate.Create(command.Title, command.Body, command.TargetAppType, command.SortOrder);
            if (!command.IsActive)
            {
                template.Update(command.Title, command.Body, command.TargetAppType, isActive: false, command.SortOrder);
            }

            adminRepository.AddTemplate(template);
            await unitOfWork.SaveChangesAsync(ct);
        }

        audit.Record(
            actor,
            command.Id is null ? AdminActions.CreateTemplate : AdminActions.UpdateTemplate,
            AuditTargets.Template,
            template.Id.ToString(CultureInfo.InvariantCulture),
            new { title = template.Title, target = template.TargetAppType, isActive = template.IsActive });
        await unitOfWork.SaveChangesAsync(ct);

        return new MessageTemplateDto(template.Id, template.Title, template.Body, template.TargetAppType, template.IsActive, template.SortOrder);
    }
}
