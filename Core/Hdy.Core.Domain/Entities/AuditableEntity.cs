using Hdy.Common.Auditing;

namespace Hdy.Domain.Entities;

/// <summary>
/// Trường kiểm toán chung cho MỌI bảng (quy ước DB của Phòng Tốt):
/// <c>CreatedBy varchar(256) not null</c>, <c>CreatedDate datetime not null default getdate()</c>,
/// <c>UpdatedBy varchar(256) not null</c>, <c>UpdatedDate datetime not null default getdate()</c>, <c>IsDeleted bit not null default 0</c>.
/// <para>
/// Các class ánh xạ xuống DB chỉ cần kế thừa — KHÔNG tự khai báo / gán các trường này. <see cref="Context.ChatDbContext"/> tự điền khi lưu:
/// thêm mới → CreatedBy = UpdatedBy = người đang thao tác (UserName; job nền = "system"), UpdatedDate = CreatedDate;
/// sửa → UpdatedBy / UpdatedDate; xoá (<c>DbSet.Remove</c>) → KHÔNG xoá dòng mà đặt IsDeleted = 1.
/// Dòng IsDeleted = 1 bị ẩn khỏi mọi truy vấn EF (global query filter, trừ Messages — tin đã thu hồi vẫn hiện "đã thu hồi").
/// </para>
/// Thời gian trong code luôn là UTC; DB lưu giờ của máy chủ (xem <see cref="Hdy.Common.DbTime"/>).
/// </summary>
public abstract class AuditableEntity
{
    public const string SystemUser = AuditDefaults.SystemUser;
    public const int UserMaxLength = AuditDefaults.UserMaxLength;

    public string CreatedBy { get; private set; } = SystemUser;

    /// <summary>Thời điểm tạo (UTC trong code). Với tin nhắn đây chính là giờ gửi.</summary>
    public DateTime CreatedDate { get; protected set; }

    public string UpdatedBy { get; private set; } = SystemUser;

    /// <summary>Lần sửa cuối (UTC trong code); bản ghi chưa sửa = <see cref="CreatedDate"/>.</summary>
    public DateTime UpdatedDate { get; private set; }

    public bool IsDeleted { get; private set; }

    /// <summary>Đánh dấu xoá mềm (vd thu hồi tin). <c>DbSet.Remove</c> cũng dẫn tới đây.</summary>
    public void SoftDelete() => IsDeleted = true;

    /// <summary>Khôi phục dòng đã xoá mềm (vd chặn lại người đã bỏ chặn — khoá chính trùng).</summary>
    public void Restore() => IsDeleted = false;

    internal void StampCreated(string user, DateTime utcNow)
    {
        CreatedBy = user;
        UpdatedBy = user;
        if (CreatedDate == default)
        {
            CreatedDate = utcNow;
        }

        UpdatedDate = CreatedDate;
    }

    internal void StampUpdated(string user, DateTime utcNow)
    {
        UpdatedBy = user;
        UpdatedDate = utcNow;
    }
}
