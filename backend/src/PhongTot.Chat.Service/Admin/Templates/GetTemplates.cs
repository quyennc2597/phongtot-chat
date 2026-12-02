using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin.Templates;

/// <summary>
/// (Admin) Mẫu tin admin (<see cref="TemplateKind.AdminReply"/>) và câu hỏi gợi ý (<see cref="TemplateKind.QuickQuestion"/>), lọc theo vai trò.
/// <paramref name="Kinds"/> rỗng / null → chỉ mẫu tin admin (giữ hành vi cũ). Mẫu tin cá nhân của môi giới KHÔNG trả ở đây.
/// </summary>
public sealed record GetTemplatesQuery(AppType? TargetAppTypeId, bool IncludeInactive = false, IReadOnlyCollection<TemplateKind>? Kinds = null);

public sealed partial class TemplateService
{
    public async Task<Result<IReadOnlyList<MessageTemplateDto>>> GetAsync(Actor actor, GetTemplatesQuery query, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        IReadOnlyCollection<TemplateKind> kinds = query.Kinds is { Count: > 0 } k ? k : [TemplateKind.AdminReply];
        var items = await adminRepository.GetTemplatesAsync(kinds, query.TargetAppTypeId, query.IncludeInactive, ct);
        return Result<IReadOnlyList<MessageTemplateDto>>.Ok(items);
    }
}
