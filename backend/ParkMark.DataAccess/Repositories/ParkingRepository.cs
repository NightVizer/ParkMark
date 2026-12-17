using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Enities;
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

        await RefreshSpotTagsAsync(parking.Floors.SelectMany(floor => floor.Spots), ct);
        return parking;
    }

    public async Task<Floor?> GetFloorByIdAsync(Guid floorId, CancellationToken ct = default)
    {
        var floor = await _parkMarkDBContext.Floors.Include(x => x.Spots).FirstOrDefaultAsync(x => x.Id == floorId, ct);
        if (floor is null)
            return null;

        await RefreshSpotTagsAsync(floor.Spots, ct);
        return floor;
    }

    public async Task<ParkingSpot?> GetParkingSpotByIdAsync(Guid spotId, CancellationToken ct = default)
    {
        var spot = await _parkMarkDBContext.ParkingSpots.FirstOrDefaultAsync(x => x.Id == spotId, ct);
        if (spot is null)
            return null;

        await RefreshSpotTagsAsync([spot], ct);
        return spot;
    }

    /// <summary>
    /// Приводит связи <c>parking_spot_tag</c> к меткам модели у всех отслеживаемых мест: недостающие связи
    /// добавляются, лишние удаляются. Вызывается перед каждым сохранением (<see cref="Transactions.UnitOfWork"/>), так
    /// что метки сохраняются и у места, добавленного к уже сохранённой парковке, и при изменении меток места (ВР11).
    /// </summary>
    internal static async Task SyncSpotTagsAsync(ParkMarkDbContext context, CancellationToken ct)
    {
        var spots = context.ChangeTracker.Entries<ParkingSpot>()
            .Where(entry => entry.State != EntityState.Detached)
            .ToArray();
        if (spots.Length == 0)
            return;

        var savedSpotIds = spots
            .Where(entry => entry.State != EntityState.Added)
            .Select(entry => entry.Entity.Id)
            .ToArray();
        List<ParkingSpotTag> savedLinks = savedSpotIds.Length == 0
            ? []
            : await context.Set<ParkingSpotTag>()
                .Where(link => savedSpotIds.Contains(link.SpotId))
                .ToListAsync(ct);
        var linksBySpot = savedLinks.ToLookup(link => link.SpotId);

        foreach (var entry in spots)
        {
            HashSet<SpotTag> wanted = entry.State == EntityState.Deleted ? [] : [.. entry.Entity.SpotTags];
            var links = linksBySpot[entry.Entity.Id].ToArray();
            context.Set<ParkingSpotTag>().RemoveRange(links.Where(link => !wanted.Contains(link.SpotTagId)));
            context.Set<ParkingSpotTag>().AddRange(wanted
                .Except(links.Select(link => link.SpotTagId))
                .Select(tag => new ParkingSpotTag { SpotId = entry.Entity.Id, SpotTagId = tag }));
        }
    }

    private async Task RefreshSpotTagsAsync(IEnumerable<ParkingSpot> spots, CancellationToken ct)
    {
        var parkingSpots = spots.ToArray();
        if (parkingSpots.Length == 0)
            return;

        var spotIds = parkingSpots.Select(spot => spot.Id).ToArray();
        var tagLinks = await _parkMarkDBContext.Set<ParkingSpotTag>()
            .Where(x => spotIds.Contains(x.SpotId))
            .Select(x => new { x.SpotId, x.SpotTagId })
            .ToListAsync(ct);
        var tagsBySpot = tagLinks.ToLookup(x => x.SpotId, x => x.SpotTagId);

        foreach (var spot in parkingSpots)
        {
            var tagsFromDb = tagsBySpot[spot.Id];
            foreach (var tag in spot.SpotTags.Except(tagsFromDb).ToArray())
                spot.RemoveTag(tag);

            foreach (var tag in tagsFromDb)
                spot.AddTag(tag);
        }
    }
}
