using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class HistoryRepository : IHistoryRepository
{
    private readonly ParkMarkDbContext _parkMarkDbContext;

    public HistoryRepository(ParkMarkDbContext parkMarkDbContext)
        => _parkMarkDbContext = parkMarkDbContext;
    public async Task AddAsync(HistoryEntry historyEntry, CancellationToken ct = default)
    {
        await _parkMarkDbContext.HistoryEntries.AddAsync(historyEntry, ct);
    }

    public Task<HistoryEntry?> GetByIdAsync(Guid historyId, CancellationToken ct = default)
    {
        return _parkMarkDbContext.Set<HistoryEntry>()
        .Include(entry => entry.BookingDetails)
        .Include(entry => entry.OccupancyDetails)
        .Include(entry => entry.AdminDetails)
        .FirstOrDefaultAsync(entry => entry.Id == historyId, ct);
    }

    /// <inheritdoc />
    public Task<RepositoryPage<HistoryEntry>> GetByUserIdAsync(
        Guid userId, string? cursor, int limit, CancellationToken ct = default)
    {
        var query = _parkMarkDbContext.HistoryEntries.Where(x => x.InitiatorUserId == userId);
        return ReadPageAsync(query, cursor, limit, ct);
    }

    public Task<RepositoryPage<HistoryEntry>> GetByDetailsKindAsync(
        HistoryDetailKind detailKind, string? cursor, int limit, CancellationToken ct = default)
    {
        var query = _parkMarkDbContext.HistoryEntries.Where(x => x.DetailKind == detailKind);
        return ReadPageAsync(query, cursor, limit, ct);
    }

    public Task<RepositoryPage<HistoryEntry>> GetByHistoryStatusAsync(
        HistoryStatus status, string? cursor, int limit, CancellationToken ct = default)
    {
        var query = _parkMarkDbContext.HistoryEntries.Where(x => x.Status == status);
        return ReadPageAsync(query, cursor, limit, ct);
    }

    /// <inheritdoc />
    public Task<RepositoryPage<HistoryEntry>> GetConflictsAsync(
        bool? open, string? cursor, int limit, CancellationToken ct = default)
    {
        var query = Conflicts();
        var resolutions = _parkMarkDbContext.OccupancyEventHistoryDetails;
        query = open switch
        {
            true => OpenOnly(query),
            false => query.Where(entry => resolutions.Any(details => details.ResolvesHistoryId == entry.Id)),
            null => query
        };
        return ReadPageAsync(query, cursor, limit, ct);
    }

    /// <inheritdoc />
    public Task<HistoryEntry?> GetConflictResolutionAsync(Guid conflictHistoryId, CancellationToken ct = default)
    {
        return WithDetails(_parkMarkDbContext.HistoryEntries)
            .FirstOrDefaultAsync(entry => entry.ActionType == HistoryActionType.OfflineConflictResolved
                && entry.OccupancyDetails!.ResolvesHistoryId == conflictHistoryId, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<HistoryEntry>> GetOpenConflictsBySpotAsync(
        Guid spotId, DateTimeOffset since, CancellationToken ct = default)
    {
        var from = since.ToUniversalTime();
        return await WithDetails(OpenOnly(Conflicts()))
            .Where(entry => entry.OccupancyDetails!.SpotId == spotId && entry.CreatedAt >= from)
            .OrderBy(entry => entry.CreatedAt)
            .ThenBy(entry => entry.Id)
            .ToListAsync(ct);
    }

    private IQueryable<HistoryEntry> Conflicts() =>
        _parkMarkDbContext.HistoryEntries.Where(entry => entry.ActionType == HistoryActionType.OfflineConflictDetected);

    /// <summary>Только конфликты без записи разрешения, которая на них ссылается.</summary>
    private IQueryable<HistoryEntry> OpenOnly(IQueryable<HistoryEntry> conflicts) =>
        conflicts.Where(entry => !_parkMarkDbContext.OccupancyEventHistoryDetails
            .Any(details => details.ResolvesHistoryId == entry.Id));

    private static IQueryable<HistoryEntry> WithDetails(IQueryable<HistoryEntry> query) =>
        query
            .Include(entry => entry.BookingDetails)
            .Include(entry => entry.OccupancyDetails)
            .Include(entry => entry.AdminDetails);

    private static async Task<RepositoryPage<HistoryEntry>> ReadPageAsync(
        IQueryable<HistoryEntry> query, string? cursor, int limit, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        if (cursor is not null)
        {
            var parts = cursor.Split('|', 2);
            if (parts.Length != 2
                || !DateTimeOffset.TryParseExact(parts[0], "O", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var createdAt)
                || !Guid.TryParseExact(parts[1], "D", out var id))
            {
                throw new ArgumentException("Некорректный курсор истории.", nameof(cursor));
            }

            var cursorCreatedAt = createdAt.ToUniversalTime();
            query = query.Where(entry => EF.Functions.LessThan(
                ValueTuple.Create(entry.CreatedAt, entry.Id),
                ValueTuple.Create(cursorCreatedAt, id)));
        }

        var fetchCount = limit == int.MaxValue ? limit : limit + 1;
        var entries = await query
            .OrderByDescending(entry => entry.CreatedAt)
            .ThenByDescending(entry => entry.Id)
            .Include(entry => entry.BookingDetails)
            .Include(entry => entry.OccupancyDetails)
            .Include(entry => entry.AdminDetails)
            .Take(fetchCount)
            .ToListAsync(ct);

        if (entries.Count <= limit)
            return new RepositoryPage<HistoryEntry>(entries, null);

        entries.RemoveAt(limit);
        var lastEntry = entries[^1];
        var nextCursor = string.Create(CultureInfo.InvariantCulture, $"{lastEntry.CreatedAt:O}|{lastEntry.Id:D}");
        return new RepositoryPage<HistoryEntry>(entries, nextCursor);
    }
}
