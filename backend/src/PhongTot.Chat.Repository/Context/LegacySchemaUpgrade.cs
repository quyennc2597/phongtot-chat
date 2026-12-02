using Microsoft.EntityFrameworkCore;

namespace PhongTot.Chat.Repository.Context;

/// <summary>
/// DB tạo trước khi bỏ schema <c>chat</c> có bảng lịch sử migration ở <c>chat.__EFMigrationsHistory</c>; EF nay tìm ở
/// <c>dbo</c> → chuyển bảng đó sang <c>dbo</c> TRƯỚC khi migrate (nếu không EF tưởng DB trống và chạy lại từ đầu).
/// Migration <c>AuditColumnsDboSchema</c> chuyển phần còn lại (các bảng nghiệp vụ). Chạy lại nhiều lần không sao.
/// </summary>
public static class LegacySchemaUpgrade
{
    public const string Sql = """
        IF OBJECT_ID(N'[chat].[__EFMigrationsHistory]', N'U') IS NOT NULL AND OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NULL
            ALTER SCHEMA [dbo] TRANSFER [chat].[__EFMigrationsHistory];
        """;

    public static Task ApplyAsync(ChatDbContext db, CancellationToken ct) => db.Database.ExecuteSqlRawAsync(Sql, ct);
}
