using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin.Templates;

/// <summary>(Admin) Danh sách mẫu tin dùng nhanh, lọc theo loại người nhận.</summary>
public sealed record GetTemplatesQuery(AppType? TargetAppType, bool IncludeInactive = false);

public sealed partial class TemplateService
{
    public async Task<Result<IReadOnlyList<MessageTemplateDto>>> GetAsync(Actor actor, GetTemplatesQuery query, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        var items = await adminRepository.GetTemplatesAsync(query.TargetAppType, query.IncludeInactive, ct);
        return Result<IReadOnlyList<MessageTemplateDto>>.Ok(items);
    }
}
