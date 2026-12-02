using System.Globalization;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Admin.Templates;

/// <summary>(Admin) Xoá hẳn mẫu tin. Mẫu cá nhân (có chủ) không thuộc quyền trang này → 404.</summary>
public sealed partial class TemplateService
{
    public async Task<Result<Unit>> DeleteAsync(Actor actor, int id, CancellationToken ct)
    {
        if (AdminGuard.Check(actor) is { } denied)
        {
            return denied;
        }

        var existing = await adminRepository.FindTemplateAsync(id, ct);
        if (existing is null || existing.OwnerParticipantId is not null)
        {
            return Error.NotFound("Không tìm thấy mẫu tin.");
        }

        adminRepository.RemoveTemplate(existing);
        audit.Record(
            actor,
            AdminActions.DeleteTemplate,
            AuditTargets.Template,
            id.ToString(CultureInfo.InvariantCulture),
            new { kind = existing.TypeId, title = existing.Title, target = existing.TargetAppTypeId });
        await unitOfWork.SaveChangesAsync(ct);

        return Unit.Value;
    }
}
