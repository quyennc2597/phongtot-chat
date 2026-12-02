using Microsoft.EntityFrameworkCore;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Entities;

namespace PhongTot.Chat.Repository.Repositories;

/// <summary>Chặn người dùng (UserBlocks) và báo cáo tin (MessageReports).</summary>
public interface IModerationRepository
{
    Task<UserBlock?> FindBlockAsync(long blockerParticipantId, long blockedParticipantId, CancellationToken ct);

    /// <summary>Như <see cref="FindBlockAsync"/> nhưng gồm cả bản ghi đã bỏ chặn (IsDeleted = 1) — để khôi phục khi chặn lại (khoá chính trùng).</summary>
    Task<UserBlock?> FindBlockIncludingDeletedAsync(long blockerParticipantId, long blockedParticipantId, CancellationToken ct);

    /// <summary>True nếu một trong hai người đã chặn người kia.</summary>
    Task<bool> IsBlockedEitherWayAsync(long participantA, long participantB, CancellationToken ct);

    void AddBlock(UserBlock block);

    void RemoveBlock(UserBlock block);

    Task<MessageReport?> FindReportAsync(long id, CancellationToken ct);

    void AddReport(MessageReport report);
}

public sealed class ModerationRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IModerationRepository
{
    public Task<UserBlock?> FindBlockAsync(long blockerParticipantId, long blockedParticipantId, CancellationToken ct) =>
        Db.UserBlocks.FirstOrDefaultAsync(b => b.BlockerParticipantId == blockerParticipantId && b.BlockedParticipantId == blockedParticipantId, ct);

    public Task<UserBlock?> FindBlockIncludingDeletedAsync(long blockerParticipantId, long blockedParticipantId, CancellationToken ct) =>
        Db.UserBlocks.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.BlockerParticipantId == blockerParticipantId && b.BlockedParticipantId == blockedParticipantId, ct);

    public Task<bool> IsBlockedEitherWayAsync(long participantA, long participantB, CancellationToken ct) =>
        Db.UserBlocks.AnyAsync(
            b => (b.BlockerParticipantId == participantA && b.BlockedParticipantId == participantB)
                || (b.BlockerParticipantId == participantB && b.BlockedParticipantId == participantA),
            ct);

    public void AddBlock(UserBlock block) => Db.UserBlocks.Add(block);

    public void RemoveBlock(UserBlock block) => Db.UserBlocks.Remove(block);

    public Task<MessageReport?> FindReportAsync(long id, CancellationToken ct) =>
        Db.MessageReports.FirstOrDefaultAsync(r => r.Id == id, ct);

    public void AddReport(MessageReport report) => Db.MessageReports.Add(report);
}
