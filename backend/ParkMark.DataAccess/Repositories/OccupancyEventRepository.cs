using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class OccupancyEventRepository : IOccupancyEventRepository
{
    private readonly ParkMarkDbContext _parkMarkDbContext;
    
    public OccupancyEventRepository(ParkMarkDbContext parkMarkDbContext)
        => _parkMarkDbContext = parkMarkDbContext;
    public async Task AddAsync(OccupancyEvent occupancyEvent, CancellationToken ct = default)
    {
        await _parkMarkDbContext.AddAsync(occupancyEvent, ct);
    }

    public async Task<OccupancyEvent?> GetByIdAsync(Guid occupancyEventId, CancellationToken ct = default)
    {
        var occupancyEvent = await _parkMarkDbContext.OccupancyEvents.FirstOrDefaultAsync(x => x.Id ==  occupancyEventId, ct);
        if (occupancyEvent is null)
            return null;
        return occupancyEvent;
    }

    /// <inheritdoc />
    public async Task<OccupancyEvent?> GetByClientEventIdAsync(Guid clientEventId, CancellationToken ct = default)
    {
        var occupancyEvent = await _parkMarkDbContext.OccupancyEvents.FirstOrDefaultAsync(x => x.ClientEventId == clientEventId, ct);
        if (occupancyEvent is null)
            return null;
        return occupancyEvent;
    }

    public async Task<IReadOnlyList<OccupancyEvent>> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        return await _parkMarkDbContext.OccupancyEvents.Where(x => x.UserId == userId).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OccupancyEvent>> GetByOccupancyStatusAsync(OccupancyStatus status, CancellationToken ct = default)
    {
        return await _parkMarkDbContext.OccupancyEvents.Where(x => x.Status == status).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OccupancyEvent>> GetByOccupancySourceAsync(OccupancySource source, CancellationToken ct = default)
    {
        return await _parkMarkDbContext.OccupancyEvents.Where(x => x.Source == source).ToListAsync(ct);
    }
}
