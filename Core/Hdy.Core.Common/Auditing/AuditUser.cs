namespace Hdy.Common.Auditing;

/// <summary>
/// Người đang thao tác trong phạm vi request / lời gọi hub (scoped) — ghi vào CreatedBy / UpdatedBy.
/// Tầng Api đặt <see cref="UserName"/> ngay khi xác định được người dùng từ JWT; job nền / seed giữ "system".
/// </summary>
public sealed class AuditUser
{
    private string _userName = AuditDefaults.SystemUser;

    public string UserName => _userName;

    public void Set(string? userName)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return;
        }

        var name = userName.Trim();
        _userName = name.Length <= AuditDefaults.UserMaxLength ? name : name[..AuditDefaults.UserMaxLength];
    }
}
