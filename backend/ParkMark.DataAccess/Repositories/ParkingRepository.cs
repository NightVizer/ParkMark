using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class ParkingRepository : IParkingRepository
{
    private readonly ParkMarkDbContext _parkMarkDBContext;

    public ParkingRepository(ParkMarkDbContext parkingMarkDBContext) =>
        _parkMarkDBContext = parkingMarkDBContext;

    /// <inheritdoc />
    public async Task AddAsync(Parking parking, CancellationToken ct = default) =>
        await _parkMarkDBContext.Parkings.AddAsync(parking, ct);

    /// <inheritdoc />
    public async Task LockAsync(Guid parkingId, CancellationToken ct = default)
    {
        if (_parkMarkDBContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Блокировка парковки берётся только в открытой транзакции.");

        await _parkMarkDBContext.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM parking WHERE id = {parkingId} FOR UPDATE", ct);
    }

    /// <inheritdoc />
    public async Task<Parking?> GetByIdAsync(Guid parkingId, CancellationToken ct = default)
    {
        var parking = await _parkMarkDBContext.Parkings
            .Include(x => x.Floors)
            .ThenInclude(floor => floor.Spots)
            .FirstOrDefaultAsync(x => x.Id == parkingId, ct);
        if (parking is null)
            return null;

        await _parkMarkDBContext.SpotTagLinks.LoadAsync(parking.Floors.SelectMany(floor => floor.Spots), ct);
        return parking;
    }

    /// <inheritdoc />
    public async Task<Parking?> GetWithoutSpotsAsync(Guid parkingId, CancellationToken ct = default) =>
        await _parkMarkDBContext.Parkings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == parkingId, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetOccupiedSpotIdsAsync(Guid parkingId, CancellationToken ct = default) =>
        await _parkMarkDBContext.ParkingSpots
            .Where(spot =>
                _parkMarkDBContext.Floors.Any(floor => floor.Id == spot.FloorId && floor.ParkingId == parkingId)
                && (spot.Status == SpotStatus.Occupied || spot.Status == SpotStatus.Questioned))
            .OrderBy(spot => spot.Id)
            .Select(spot => spot.Id)
            .ToListAsync(ct);

    public async Task<Floor?> GetFloorByIdAsync(Guid floorId, CancellationToken ct = default)
    {
        var floor = await _parkMarkDBContext.Floors.Include(x => x.Spots).FirstOrDefaultAsync(x => x.Id == floorId, ct);
        if (floor is null)
            return null;

        await _parkMarkDBContext.SpotTagLinks.LoadAsync(floor.Spots, ct);
        return floor;
    }

    public async Task<ParkingSpot?> GetParkingSpotByIdAsync(Guid spotId, CancellationToken ct = default)
    {
        var spot = await _parkMarkDBContext.ParkingSpots.FirstOrDefaultAsync(x => x.Id == spotId, ct);
        if (spot is null)
            return null;

        await _parkMarkDBContext.SpotTagLinks.LoadAsync([spot], ct);
        return spot;
    }
}
