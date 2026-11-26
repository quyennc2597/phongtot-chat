using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Exceptions;

namespace PhongTot.Chat.Repository.Repositories;

/// <summary>
/// Đơn vị công việc dùng chung một <see cref="ChatDbContext"/> (scoped) cho mọi repository trong request,
/// giống <c>IUnitOfWorkAsync</c> của pfr-api.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Lưu thay đổi. Vi phạm unique index ném <see cref="UniqueConstraintViolationException"/>.</summary>
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>
    /// Chạy <paramref name="action"/> trong một transaction có retry (execution strategy).
    /// Quy tắc ADR-0013: action phải tự gọi <see cref="ClearTracking"/> và tải lại dữ liệu ở đầu mỗi lần chạy.
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct);

    /// <summary>Bỏ mọi entity đang theo dõi (dùng sau khi lưu thất bại hoặc đầu lambda transaction).</summary>
    void ClearTracking();
}

/// <inheritdoc />
public sealed class UnitOfWork(ChatDbContext db) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            // Đã nằm trong transaction ngoài: không lồng thêm.
            return action(ct);
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            (Context: db, Action: action),
            static async (_, state, token) =>
            {
                await using var tx = await state.Context.Database.BeginTransactionAsync(token);
                var result = await state.Action(token);
                await tx.CommitAsync(token);
                return result;
            },
            verifySucceeded: null,
            ct);
    }

    public void ClearTracking() => db.ChangeTracker.Clear();
}
