using System.Globalization;
using FluentValidation;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin.Templates;

/// <summary>(Admin) Tạo (Id = null, POST) hoặc sửa (PUT) mẫu tin admin / câu hỏi gợi ý. Sửa không đổi được loại (<see cref="TypeId"/> chỉ dùng khi tạo).</summary>
public sealed record SaveTemplateCommand(int? Id, string Title, string Body, AppType? TargetAppTypeId, bool IsActive = true, int SortOrder = 0, TemplateKind TypeId = TemplateKind.AdminReply);

public sealed class SaveTemplateValidator : AbstractValidator<SaveTemplateCommand>
{
    public SaveTemplateValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.TargetAppTypeId).Must(t => t is null or AppType.Customer or AppType.Broker or AppType.Host)
            .When(x => x.TypeId != TemplateKind.Greeting)
            .WithMessage("Loại người nhận không hợp lệ.");
        // Lời chào mặc định: bên CHÀO là Phòng Tốt Hỗ trợ (Admin), môi giới hoặc chủ nhà.
        RuleFor(x => x.TargetAppTypeId).Must(t => t is AppType.Admin or AppType.Broker or AppType.Host)
            .When(x => x.TypeId == TemplateKind.Greeting)
            .WithMessage("Chọn lời chào của Phòng Tốt Hỗ trợ, môi giới hoặc chủ nhà.");
        RuleFor(x => x.Body).MaximumLength(500).When(x => x.TypeId == TemplateKind.Greeting).WithMessage("Lời chào tối đa 500 ký tự.");
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10_000);
        RuleFor(x => x.TypeId).Must(k => k is TemplateKind.AdminReply or TemplateKind.QuickQuestion or TemplateKind.Greeting).WithMessage("Loại mẫu tin không hợp lệ.");
        // Câu hỏi gợi ý hiện thành chip → ngắn.
        RuleFor(x => x.Body).MaximumLength(150).When(x => x.TypeId == TemplateKind.QuickQuestion).WithMessage("Câu hỏi gợi ý tối đa 150 ký tự.");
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
            if (existing is null || existing.OwnerParticipantId is not null)
            {
                return Error.NotFound("Không tìm thấy mẫu tin.");
            }

            existing.Update(command.Title, command.Body, command.TargetAppTypeId, command.IsActive, command.SortOrder);
            template = existing;
        }
        else
        {
            template = MessageTemplate.Create(command.Title, command.Body, command.TargetAppTypeId, command.SortOrder, command.TypeId);
            if (!command.IsActive)
            {
                template.Update(command.Title, command.Body, command.TargetAppTypeId, isActive: false, command.SortOrder);
            }

            adminRepository.AddTemplate(template);
            await unitOfWork.SaveChangesAsync(ct);
        }

        audit.Record(
            actor,
            command.Id is null ? AdminActions.CreateTemplate : AdminActions.UpdateTemplate,
            AuditTargets.Template,
            template.Id.ToString(CultureInfo.InvariantCulture),
            new { kind = template.TypeId, title = template.Title, target = template.TargetAppTypeId, isActive = template.IsActive });
        await unitOfWork.SaveChangesAsync(ct);

        return new MessageTemplateDto(template.Id, template.Title, template.Body, template.TargetAppTypeId, template.IsActive, template.SortOrder, template.TypeId);
    }
}
