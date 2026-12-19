using System.Data;
using System.Text;
using Dapper;
using Hdy.Common.Enums;
using Hdy.Domain.Context;
using Hdy.Domain.Entities;
using Hdy.Dto.Models;
using Microsoft.EntityFrameworkCore;

namespace Hdy.Repository.Repositories;

/// <summary>Người tham gia chat (ChatParticipants).</summary>
public interface IParticipantRepository
{
    Task<ChatParticipant?> FindByIdAsync(long id, CancellationToken ct);

    Task<ChatParticipant?> FindByUserAsync(string userId, AppType appType, CancellationToken ct);

    /// <summary>Theo tên đăng nhập pfr-api (UserName) + app — khi pfr-api không cho biết Id tài khoản.</summary>
    Task<ChatParticipant?> FindByUserNameAsync(string userName, AppType appType, CancellationToken ct);

    /// <summary>Theo số điện thoại đầy đủ (các dạng chữ số tương đương, vd. 09… / 849…) + app. Tối đa 2 bản ghi (để biết có trùng).</summary>
    Task<IReadOnlyList<ChatParticipant>> FindByPhoneAsync(IReadOnlyCollection<string> phones, AppType appType, CancellationToken ct);

    void Add(ChatParticipant participant);

    /// <summary>Admin "Nhắn tin mới": tìm theo tên / SĐT đã che / UserId / UserName. Bỏ người bị Banned.</summary>
    Task<IReadOnlyList<ParticipantDto>> SearchAsync(AppType? appType, string? keyword, int limit, CancellationToken ct);

    /// <summary>Duyệt participant theo keyset (Id tăng dần) để gửi thông báo hàng loạt.</summary>
    Task<IReadOnlyList<long>> GetIdsByAppTypesAsync(IReadOnlyCollection<AppType> appTypes, long afterId, int take, CancellationToken ct);

    /// <summary>Người nhận push qua pfr-api: UserName + app của các participant (bỏ người thiếu UserName / bị cấm).</summary>
    Task<IReadOnlyList<PushTarget>> GetPushTargetsAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    /// <summary>Nhân viên hỗ trợ: admin (AppType 4) chưa bị cấm, kèm số hội thoại Hỗ trợ đang mở được giao (D-047).</summary>
    Task<IReadOnlyList<SupportStaffDto>> GetSupportStaffAsync(CancellationToken ct);
}

public sealed class ParticipantRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IParticipantRepository
{
    public Task<ChatParticipant?> FindByIdAsync(long id, CancellationToken ct) =>
        Db.Participants.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<ChatParticipant?> FindByUserAsync(string userId, AppType appType, CancellationToken ct) =>
        Db.Participants.FirstOrDefaultAsync(p => p.UserId == userId && p.AppTypeId == appType, ct);

    public Task<ChatParticipant?> FindByUserNameAsync(string userName, AppType appType, CancellationToken ct)
    {
        var name = userName.Trim();
        return Db.Participants
            .Where(p => p.UserName == name && p.AppTypeId == appType)
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<ChatParticipant>> FindByPhoneAsync(IReadOnlyCollection<string> phones, AppType appType, CancellationToken ct) =>
        await Db.Participants
            .Where(p => p.Phone != null && phones.Contains(p.Phone) && p.AppTypeId == appType)
            .OrderBy(p => p.Id)
            .Take(2)
            .ToListAsync(ct);

    public void Add(ChatParticipant participant) => Db.Participants.Add(participant);

    public async Task<IReadOnlyList<ParticipantDto>> SearchAsync(AppType? appType, string? keyword, int limit, CancellationToken ct)
    {
        var sql = new StringBuilder("""
            SELECT TOP (@Limit) p.Id, p.UserId, p.UserName, p.AppTypeId, p.DisplayName, p.AvatarUrl, p.PhoneMasked, p.Phone, p.StatusId
            FROM dbo.ChatParticipants p
            WHERE p.StatusId <> 3
            """);
        sql.Append(appType is null ? " AND p.AppTypeId <> 4" : " AND p.AppTypeId = @AppType");
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            sql.Append(" AND (p.DisplayName LIKE @Kw ESCAPE '\\' OR p.PhoneMasked LIKE @Kw ESCAPE '\\' OR p.Phone LIKE @Kw ESCAPE '\\' OR p.UserId = @KwExact OR p.UserName = @KwExact)");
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
            Phone = r.Phone,
            StatusId = r.StatusId,
        }).ToList();
    }

    public async Task<IReadOnlyList<SupportStaffDto>> GetSupportStaffAsync(CancellationToken ct)
    {
        // Ít người (đội hỗ trợ) → đếm bằng subquery; IX theo AssignedAdminParticipantId không bắt buộc.
        const string sql = """
            SELECT TOP (500) p.Id, p.DisplayName, p.AvatarUrl,
                   (SELECT COUNT(*) FROM dbo.Conversations c
                     WHERE c.TypeId = 2 AND c.StatusId = 1 AND c.AssignedAdminParticipantId = p.Id) AS OpenAssigned
            FROM dbo.ChatParticipants p
            WHERE p.AppTypeId = 4 AND p.StatusId <> 3
            ORDER BY p.DisplayName, p.Id;
            """;
        var rows = await QueryAsync<SupportStaffRow>(sql, null, ct);
        return rows.Select(r => new SupportStaffDto(r.Id, r.DisplayName, r.AvatarUrl, r.OpenAssigned)).ToList();
    }

    public async Task<IReadOnlyList<PushTarget>> GetPushTargetsAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await Db.Participants.AsNoTracking()
            .Where(p => ids.Contains(p.Id) && p.UserName != null && p.UserName != "" && p.StatusId != ParticipantStatus.Banned)
            .Select(p => new PushTarget(p.UserName!, p.AppTypeId, p.Id))
            .ToListAsync(ct);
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

/// <summary>Một người nhận push: tên đăng nhập pfr-api + app.</summary>
public sealed record PushTarget(string UserName, AppType AppTypeId, long ParticipantId = 0);
