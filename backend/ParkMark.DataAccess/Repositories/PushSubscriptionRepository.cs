using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class PushSubscriptionRepository : IPushSubscriptionRepository
{
    private readonly ParkMarkDbContext _parkMarkDbContext;

    public PushSubscriptionRepository(ParkMarkDbContext parkMarkDbContext)
        => _parkMarkDbContext = parkMarkDbContext;
    public async Task AddAsync(PushSubscription pushSubscription, CancellationToken ct = default)
    {
        await _parkMarkDbContext.PushSubscriptions.AddAsync(pushSubscription, ct);
    }

    public async Task<PushSubscription?> GetByIdAsync(Guid pushSubscriptionId, CancellationToken ct = default)
    {
        var pushsubscription = await _parkMarkDbContext.PushSubscriptions.FirstOrDefaultAsync(x => x.Id ==  pushSubscriptionId, ct);
        if (pushsubscription is null)
            return null;
        return pushsubscription;
    }

    public async Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct = default)
    {
        var pushsubscription = await _parkMarkDbContext.PushSubscriptions.FirstOrDefaultAsync(x => x.Endpoint == endpoint, ct);
        if (pushsubscription is null)
            return null;
        return pushsubscription;
    }

    public async Task<IReadOnlyList<PushSubscription>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        var subscriptions = await _parkMarkDbContext.PushSubscriptions.Where(x => x.UserId == userId && x.RevokedAt == null).ToListAsync(ct);
        return subscriptions.Where(x => x.IsActive()).ToList();
    }
}
