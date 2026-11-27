using System.Data;
using System.Text;
using Dapper;
using Microsoft.EntityFrameworkCore;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Models;

namespace PhongTot.Chat.Repository.Repositories;

/// <summary>Dữ liệu dành cho quản trị: mẫu tin (kể cả câu hỏi gợi ý / mẫu tin cá nhân), thông báo hàng loạt, nhật ký thao tác admin.</summary>
public interface IAdminRepository
{
    Task<MessageTemplate?> FindTemplateAsync(int id, CancellationToken ct);

    /// <summary>Mẫu tin của admin theo loại (KHÔNG gồm mẫu cá nhân). <paramref name="targetAppType"/>: mẫu cho mọi người hoặc đúng loại đó.</summary>
    Task<IReadOnlyList<MessageTemplateDto>> GetTemplatesAsync(IReadOnlyCollection<TemplateKind> kinds, AppType? targetAppType, bool includeInactive, CancellationToken ct);

    Task<IReadOnlyList<MessageTemplateDto>> GetPersonalTemplatesAsync(long ownerParticipantId, CancellationToken ct);

    Task<int> CountPersonalTemplatesAsync(long ownerParticipantId, CancellationToken ct);

    /// <summary>Lời chào riêng của một người (tối đa 1).</summary>
    Task<MessageTemplate?> FindPersonalGreetingAsync(long ownerParticipantId, CancellationToken ct);

    void AddTemplate(MessageTemplate template);

    void RemoveTemplate(MessageTemplate template);

    Task<Broadcast?> FindBroadcastAsync(long id, CancellationToken ct);

    void AddBroadcast(Broadcast broadcast);

    void AddAuditLog(AdminAuditLog log);
}

public sealed class AdminRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IAdminRepository
{
    public Task<MessageTemplate?> FindTemplateAsync(int id, CancellationToken ct) =>
        Db.MessageTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task<IReadOnlyList<MessageTemplateDto>> GetTemplatesAsync(IReadOnlyCollection<TemplateKind> kinds, AppType? targetAppType, bool includeInactive, CancellationToken ct)
    {
        var sql = new StringBuilder("SELECT Id, Kind, Title, Body, TargetAppType, IsActive, SortOrder FROM chat.MessageTemplates WHERE Kind IN @Kinds AND OwnerParticipantId IS NULL");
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
        // int[] (KHÔNG byte[] — Dapper coi byte[] là varbinary, không bung thành danh sách IN).
        parameters.Add("Kinds", kinds.Where(k => k != TemplateKind.Personal).Select(k => (int)k).ToArray());
        if (targetAppType is { } target)
        {
            parameters.Add("Target", (byte)target, DbType.Byte);
        }

        var rows = await QueryAsync<TemplateRow>(sql.ToString(), parameters, ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<IReadOnlyList<MessageTemplateDto>> GetPersonalTemplatesAsync(long ownerParticipantId, CancellationToken ct)
    {
        const string sql = """
            SELECT Id, Kind, Title, Body, TargetAppType, IsActive, SortOrder FROM chat.MessageTemplates
            WHERE Kind = @Kind AND OwnerParticipantId = @Owner
            ORDER BY SortOrder, Id;
            """;
        var rows = await QueryAsync<TemplateRow>(sql, new { Kind = (byte)TemplateKind.Personal, Owner = ownerParticipantId }, ct);
        return rows.Select(ToDto).ToList();
    }

    public Task<int> CountPersonalTemplatesAsync(long ownerParticipantId, CancellationToken ct) =>
        Db.MessageTemplates.CountAsync(t => t.Kind == TemplateKind.Personal && t.OwnerParticipantId == ownerParticipantId, ct);

    public Task<MessageTemplate?> FindPersonalGreetingAsync(long ownerParticipantId, CancellationToken ct) =>
        Db.MessageTemplates.FirstOrDefaultAsync(t => t.Kind == TemplateKind.Greeting && t.OwnerParticipantId == ownerParticipantId, ct);

    public void AddTemplate(MessageTemplate template) => Db.MessageTemplates.Add(template);

    public void RemoveTemplate(MessageTemplate template) => Db.MessageTemplates.Remove(template);

    private static MessageTemplateDto ToDto(TemplateRow r) => new(r.Id, r.Title, r.Body, r.TargetAppType, r.IsActive, r.SortOrder, r.Kind);

    public Task<Broadcast?> FindBroadcastAsync(long id, CancellationToken ct) =>
        Db.Broadcasts.FirstOrDefaultAsync(b => b.Id == id, ct);

    public void AddBroadcast(Broadcast broadcast) => Db.Broadcasts.Add(broadcast);

    public void AddAuditLog(AdminAuditLog log) => Db.AdminAuditLogs.Add(log);
}
