namespace Hdy.Common.Auditing;

/// <summary>Giá trị mặc định cột kiểm toán (CreatedBy / UpdatedBy) — dùng chung Domain và tầng web.</summary>
public static class AuditDefaults
{
    /// <summary>Người thao tác khi không có người dùng (job nền, seed, script).</summary>
    public const string SystemUser = "system";

    /// <summary>Độ dài tối đa CreatedBy / UpdatedBy (varchar(256)).</summary>
    public const int UserMaxLength = 256;
}
