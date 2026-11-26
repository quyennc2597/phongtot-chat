using System.Data;
using System.Text;
using Dapper;
using Microsoft.EntityFrameworkCore;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Models;

namespace PhongTot.Chat.Repository.Repositories;

/// <summary>Dữ liệu dành cho quản trị: mẫu tin, thông báo hàng loạt, nhật ký thao tác admin.</summary>
public interface IAdminRepository
{
    Task<MessageTemplate?> FindTemplateAsync(int id, CancellationToken ct);

    Task<IReadOnlyList<MessageTemplateDto>> GetTemplatesAsync(AppType? targetAppType, bool includeInactive, CancellationToken ct);

    void AddTemplate(MessageTemplate template);

    Task<Broadcast?> FindBroadcastAsync(long id, CancellationToken ct);

    void AddBroadcast(Broadcast broadcast);

    void AddAuditLog(AdminAuditLog log);
}

public sealed class AdminRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IAdminRepository
{
    public Task<MessageTemplate?> FindTemplateAsync(int id, CancellationToken ct) =>
        Db.MessageTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task<IReadOnlyList<MessageTemplateDto>> GetTemplatesAsync(AppType? targetAppType, bool includeInactive, CancellationToken ct)
    {
        var sql = new StringBuilder("SELECT Id, Title, Body, TargetAppType, IsActive, SortOrder FROM chat.MessageTemplates WHERE 1 = 1");
        if (!includeInactive)
        {
            sql.Append(" AND IsActive = 1");
        }

        if (targetAppType is not null)
        {
            sql.Append(" AND (TargetAppType IS NULL OR TargetAppType = @Target)");
        }

        sql.Append(" ORDER BY SortOrder, Id;");
        var parameters = new DynamicParameters();
        if (targetAppType is { } target)
        {
            parameters.Add("Target", (byte)target, DbType.Byte);
        }

        var rows = await QueryAsync<TemplateRow>(sql.ToString(), parameters, ct);
        return rows.Select(r => new MessageTemplateDto(r.Id, r.Title, r.Body, r.TargetAppType, r.IsActive, r.SortOrder)).ToList();
    }

    public void AddTemplate(MessageTemplate template) => Db.MessageTemplates.Add(template);

    public Task<Broadcast?> FindBroadcastAsync(long id, CancellationToken ct) =>
        Db.Broadcasts.FirstOrDefaultAsync(b => b.Id == id, ct);

    public void AddBroadcast(Broadcast broadcast) => Db.Broadcasts.Add(broadcast);

    public void AddAuditLog(AdminAuditLog log) => Db.AdminAuditLogs.Add(log);
}
