using System.Data;
using System.Text;
using Dapper;
using Microsoft.EntityFrameworkCore;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Models;

namespace PhongTot.Chat.Repository.Repositories;

/// <summary>Người tham gia chat (ChatParticipants).</summary>
public interface IParticipantRepository
{
    Task<ChatParticipant?> FindByIdAsync(long id, CancellationToken ct);

    Task<ChatParticipant?> FindByUserAsync(string userId, AppType appType, CancellationToken ct);

    void Add(ChatParticipant participant);

    /// <summary>Admin "Nhắn tin mới": tìm theo tên / SĐT đã che / UserId / UserName. Bỏ người bị Banned.</summary>
    Task<IReadOnlyList<ParticipantDto>> SearchAsync(AppType? appType, string? keyword, int limit, CancellationToken ct);

    /// <summary>Duyệt participant theo keyset (Id tăng dần) để gửi thông báo hàng loạt.</summary>
    Task<IReadOnlyList<long>> GetIdsByAppTypesAsync(IReadOnlyCollection<AppType> appTypes, long afterId, int take, CancellationToken ct);
}

public sealed class ParticipantRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IParticipantRepository
{
    public Task<ChatParticipant?> FindByIdAsync(long id, CancellationToken ct) =>
        Db.Participants.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<ChatParticipant?> FindByUserAsync(string userId, AppType appType, CancellationToken ct) =>
        Db.Participants.FirstOrDefaultAsync(p => p.UserId == userId && p.AppTypeId == appType, ct);

    public void Add(ChatParticipant participant) => Db.Participants.Add(participant);

    public async Task<IReadOnlyList<ParticipantDto>> SearchAsync(AppType? appType, string? keyword, int limit, CancellationToken ct)
    {
        var sql = new StringBuilder("""
            SELECT TOP (@Limit) p.Id, p.UserId, p.UserName, p.AppTypeId, p.DisplayName, p.AvatarUrl, p.PhoneMasked, p.StatusId
            FROM dbo.ChatParticipants p
            WHERE p.StatusId <> 3
            """);
        sql.Append(appType is null ? " AND p.AppTypeId <> 4" : " AND p.AppTypeId = @AppType");
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            sql.Append(" AND (p.DisplayName LIKE @Kw ESCAPE '\\' OR p.PhoneMasked LIKE @Kw ESCAPE '\\' OR p.UserId = @KwExact OR p.UserName = @KwExact)");
        }

        sql.Append("\nORDER BY p.DisplayName, p.Id;");

        var parameters = new DynamicParameters();
        parameters.Add("Limit", Math.Clamp(limit, 1, 100), DbType.Int32);
        if (appType is { } type)
        {
            parameters.Add("AppType", (byte)type, DbType.Byte);
        }

        AddKeyword(parameters, keyword);
        var rows = await QueryAsync<ParticipantRow>(sql.ToString(), parameters, ct);
        return rows.Select(r => new ParticipantDto
        {
            ParticipantId = r.Id,
            UserId = r.UserId,
            UserName = r.UserName,
            AppTypeId = r.AppTypeId,
            DisplayName = r.DisplayName,
            AvatarUrl = r.AvatarUrl,
            PhoneMasked = r.PhoneMasked,
            StatusId = r.StatusId,
        }).ToList();
    }

    public async Task<IReadOnlyList<long>> GetIdsByAppTypesAsync(IReadOnlyCollection<AppType> appTypes, long afterId, int take, CancellationToken ct)
    {
        if (appTypes.Count == 0)
        {
            return [];
        }

        // Keyset theo Id (IX_Participants_AppType (AppType, Id)), không OFFSET.
        const string sql = """
            SELECT TOP (@Take) p.Id
            FROM dbo.ChatParticipants p
            WHERE p.AppTypeId IN @Types AND p.Id > @After AND p.StatusId <> 3
            ORDER BY p.Id;
            """;

        // int[] (không phải byte[]: Dapper coi byte[] là varbinary, không mở rộng thành danh sách IN).
        var types = appTypes.Distinct().Select(t => (int)t).ToArray();
        return await QueryAsync<long>(sql, new { Take = Math.Clamp(take, 1, 5000), Types = types, After = afterId }, ct);
    }
}
