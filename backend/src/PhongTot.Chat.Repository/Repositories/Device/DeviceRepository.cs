using Microsoft.EntityFrameworkCore;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Entities;

namespace PhongTot.Chat.Repository.Repositories;

/// <summary>Token FCM của thiết bị.</summary>
public interface IDeviceRepository
{
    Task<DeviceToken?> FindByTokenAsync(string token, CancellationToken ct);

    Task<IReadOnlyList<DeviceToken>> GetByParticipantsAsync(IReadOnlyCollection<long> participantIds, CancellationToken ct);

    void Add(DeviceToken device);

    void Remove(DeviceToken device);
}

public sealed class DeviceRepositoryImpl(ChatDbContext db, SqlConnectionFactory connections)
    : RepositoryBase(db, connections), IDeviceRepository
{
    public Task<DeviceToken?> FindByTokenAsync(string token, CancellationToken ct) =>
        Db.DeviceTokens.FirstOrDefaultAsync(d => d.Token == token, ct);

    public async Task<IReadOnlyList<DeviceToken>> GetByParticipantsAsync(IReadOnlyCollection<long> participantIds, CancellationToken ct)
    {
        if (participantIds.Count == 0)
        {
            return [];
        }

        var ids = participantIds.Distinct().ToList();
        return await Db.DeviceTokens.Where(d => ids.Contains(d.ParticipantId)).ToListAsync(ct);
    }

    public void Add(DeviceToken device) => Db.DeviceTokens.Add(device);

    public void Remove(DeviceToken device) => Db.DeviceTokens.Remove(device);
}
