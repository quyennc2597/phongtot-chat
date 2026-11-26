using System.Data;
using Dapper;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Models;

namespace PhongTot.Chat.Repository.Repositories;

/// <summary>
/// Lớp nền cho mọi <c>*RepositoryImpl</c>: GHI bằng EF Core (<see cref="Db"/>), ĐỌC nặng bằng Dapper (<see cref="QueryAsync{T}"/>).
/// Quy tắc SQL: mọi giá trị đi qua tham số; chỉ ghép các đoạn hằng; phân trang keyset (KHÔNG OFFSET);
/// một truy vấn cho mỗi trang (không N+1).
/// </summary>
public abstract class RepositoryBase(ChatDbContext db, SqlConnectionFactory connections)
{
    protected ChatDbContext Db { get; } = db;

    protected async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? parameters, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        var result = await connection.QueryAsync<T>(new CommandDefinition(sql, parameters, cancellationToken: ct));
        return result.AsList();
    }

    protected async Task<T?> ScalarAsync<T>(string sql, object? parameters, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        return await connection.ExecuteScalarAsync<T>(new CommandDefinition(sql, parameters, cancellationToken: ct));
    }

    /// <summary>Thêm @Kw (LIKE, đã thoát ký tự đại diện) và @KwExact (so khớp tuyệt đối).</summary>
    protected static void AddKeyword(DynamicParameters parameters, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return;
        }

        var trimmed = keyword.Trim();
        if (trimmed.Length > 100)
        {
            trimmed = trimmed[..100];
        }

        parameters.Add("Kw", "%" + EscapeLike(trimmed) + "%", DbType.String, size: 210);
        parameters.Add("KwExact", trimmed, DbType.String, size: 100);
    }

    /// <summary>Tham số keyset (LastMessageAt, Id) + từ khoá dùng chung cho danh sách hội thoại.</summary>
    protected static void AddConversationFilters(DynamicParameters parameters, DateTime? cursorAt, Guid? cursorId, string? keyword)
    {
        if (cursorAt is { } at && cursorId is { } id)
        {
            // DbType.DateTime2: tránh SqlClient gửi kiểu datetime (làm tròn 1/300s) → so sánh keyset sai.
            parameters.Add("CursorAt", DateTime.SpecifyKind(at, DateTimeKind.Unspecified), DbType.DateTime2);
            parameters.Add("CursorId", id, DbType.Guid);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            AddKeyword(parameters, keyword);
            parameters.Add("SupportName", SupportIdentity.DisplayName, DbType.String, size: 100);
        }
    }

    /// <summary>Thoát ký tự đại diện của LIKE (dùng ESCAPE '\').</summary>
    internal static string EscapeLike(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal)
        .Replace("[", "\\[", StringComparison.Ordinal);

    protected static DateTime? AsUtc(DateTime? value) => value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
}
