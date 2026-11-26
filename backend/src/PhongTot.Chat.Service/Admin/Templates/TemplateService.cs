using FluentValidation;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin.Templates;

/// <summary>(Admin) Mẫu tin dùng nhanh.</summary>
public interface ITemplateService
{
    Task<Result<IReadOnlyList<MessageTemplateDto>>> GetAsync(Actor actor, GetTemplatesQuery query, CancellationToken ct);

    /// <summary>Tạo (Id = null) hoặc sửa mẫu tin.</summary>
    Task<Result<MessageTemplateDto>> SaveAsync(Actor actor, SaveTemplateCommand command, CancellationToken ct);
}

/// <inheritdoc cref="ITemplateService" />
public sealed partial class TemplateService(
    IAdminRepository adminRepository,
    IUnitOfWork unitOfWork,
    AdminAuditWriter audit,
    IValidator<SaveTemplateCommand> saveValidator) : ITemplateService;
