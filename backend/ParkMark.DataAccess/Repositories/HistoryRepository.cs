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
    public Task<Guid?> GetLatestBookingEntryIdAsync(Guid bookingId, CancellationToken ct = default) =>
        _parkMarkDbContext.HistoryEntries
            .Where(entry => entry.BookingDetails != null && entry.BookingDetails.BookingId == bookingId)
            .OrderByDescending(entry => entry.CreatedAt)
            .ThenByDescending(entry => entry.Id)
            .Select(entry => (Guid?)entry.Id)
            .FirstOrDefaultAsync(ct);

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

    /// <inheritdoc />
    public Task<RepositoryPage<HistoryEntry>> SearchAsync(
        HistorySearchFilter filter, string? cursor, int limit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var identifiedAfter = filter.AnonymizedUpTo.ToUniversalTime();
        var query = _parkMarkDbContext.HistoryEntries.Where(entry => entry.ParkingId == filter.ParkingId);
        if (filter.From is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            query = query.Where(entry => entry.CreatedAt >= fromUtc);
        }

        if (filter.To is { } to)
        {
            var toUtc = to.ToUniversalTime();
            query = query.Where(entry => entry.CreatedAt < toUtc);
        }

        if (filter.FloorId is { } floorId)
        {
            var floorSpots = _parkMarkDbContext.ParkingSpots.Where(spot => spot.FloorId == floorId).Select(spot => spot.Id);
            query = query.Where(entry =>
                (entry.OccupancyDetails != null && floorSpots.Contains(entry.OccupancyDetails.SpotId))
                || (entry.AdminDetails != null && floorSpots.Contains(entry.AdminDetails.SpotId))
                || (entry.BookingDetails != null && entry.CreatedAt > identifiedAfter
                    && _parkMarkDbContext.Bookings.Any(booking => booking.Id == entry.BookingDetails.BookingId
                        && booking.AssignedSpotId != null && floorSpots.Contains(booking.AssignedSpotId.Value))));
        }

        foreach (var word in LikePattern.Words(filter.Search ?? ""))
        {
            var pattern = LikePattern.Containing(word);
            var spots = _parkMarkDbContext.ParkingSpots
                .Where(spot => EF.Functions.ILike(spot.Number, pattern, LikePattern.Escape))
                .Select(spot => spot.Id);
            var users = _parkMarkDbContext.Users
                .Where(user => EF.Functions.ILike(user.LastName, pattern, LikePattern.Escape)
                    || EF.Functions.ILike(user.FirstName, pattern, LikePattern.Escape)
                    || (user.MiddleName != null && EF.Functions.ILike(user.MiddleName, pattern, LikePattern.Escape))
                    || EF.Functions.ILike(user.EmployeeId, pattern, LikePattern.Escape))
                .Select(user => user.Id);
            query = query.Where(entry =>
                (entry.OccupancyDetails != null && spots.Contains(entry.OccupancyDetails.SpotId))
                || (entry.AdminDetails != null && spots.Contains(entry.AdminDetails.SpotId))
                || (entry.CreatedAt > identifiedAfter
                    && ((entry.InitiatorUserId != null && users.Contains(entry.InitiatorUserId.Value))
                        || (entry.AdminDetails != null && entry.AdminDetails.AffectedUserId != null
                            && users.Contains(entry.AdminDetails.AffectedUserId.Value))
                        || (entry.BookingDetails != null && _parkMarkDbContext.Bookings.Any(booking =>
                            booking.Id == entry.BookingDetails.BookingId
                            && ((booking.UserId != null && users.Contains(booking.UserId.Value))
                                || (booking.AssignedSpotId != null && spots.Contains(booking.AssignedSpotId.Value)))))
                        || (entry.OccupancyDetails != null && _parkMarkDbContext.OccupancyEvents.Any(action =>
                            action.Id == entry.OccupancyDetails.OccupancyEventId
                            && action.UserId != null && users.Contains(action.UserId.Value))))));
        }

        return ReadPageAsync(query, cursor, limit, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<HistoryEntry>> GetByActionAsync(
        Guid parkingId,
        HistoryActionType actionType,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        var fromUtc = from.ToUniversalTime();
        var toUtc = to.ToUniversalTime();
        return await WithDetails(_parkMarkDbContext.HistoryEntries)
            .Where(entry => entry.ParkingId == parkingId && entry.ActionType == actionType
                && entry.CreatedAt >= fromUtc && entry.CreatedAt < toUtc)
            .OrderBy(entry => entry.CreatedAt)
            .ThenBy(entry => entry.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SpotTransition>> GetSpotTransitionsAsync(
        Guid parkingId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        var fromUtc = from.ToUniversalTime();
        var toUtc = to.ToUniversalTime();
        var rows = TransitionRows(parkingId);
        var lastBefore = rows.Where(row => row.At <= fromUtc)
            .GroupBy(row => row.SpotId)
            .Select(group => new { SpotId = group.Key, At = group.Max(row => row.At) });
        var firstAfter = rows.Where(row => row.At >= toUtc)
            .GroupBy(row => row.SpotId)
            .Select(group => new { SpotId = group.Key, At = group.Min(row => row.At) });
        var found = await rows
            .Where(row => (row.At > fromUtc && row.At < toUtc)
                || lastBefore.Any(last => last.SpotId == row.SpotId && last.At == row.At)
                || firstAfter.Any(first => first.SpotId == row.SpotId && first.At == row.At))
            .OrderBy(row => row.SpotId)
            .ThenBy(row => row.At)
            .ThenBy(row => row.HistoryId)
            .ToListAsync(ct);
        return found
            .Select(row => new SpotTransition(row.HistoryId, row.SpotId, row.At, row.Previous, row.New))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SpotClosingChange>> GetSpotClosingChangesAsync(
        Guid parkingId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        var fromUtc = from.ToUniversalTime();
        var toUtc = to.ToUniversalTime();
        var rows = ClosingRows(parkingId);
        var lastBefore = rows.Where(row => row.At <= fromUtc)
            .GroupBy(row => row.SpotId)
            .Select(group => new { SpotId = group.Key, At = group.Max(row => row.At) });
        var firstAfter = rows.Where(row => row.At >= toUtc)
            .GroupBy(row => row.SpotId)
            .Select(group => new { SpotId = group.Key, At = group.Min(row => row.At) });
        var found = await rows
            .Where(row => (row.At > fromUtc && row.At < toUtc)
                || lastBefore.Any(last => last.SpotId == row.SpotId && last.At == row.At)
                || firstAfter.Any(first => first.SpotId == row.SpotId && first.At == row.At))
            .OrderBy(row => row.SpotId)
            .ThenBy(row => row.At)
            .ThenBy(row => row.HistoryId)
            .ToListAsync(ct);
        return found
            .Select(row => new SpotClosingChange(row.HistoryId, row.SpotId, row.At, row.IsActive))
            .ToList();
    }

    /// <summary>
    /// Закрытия и открытия мест парковки по записям действий администратора: по виду действия, а у записей без него —
    /// по переходу между «свободно» и «недоступно».
    /// </summary>
    private IQueryable<ClosingRow> ClosingRows(Guid parkingId) =>
        from entry in _parkMarkDbContext.HistoryEntries
        join details in _parkMarkDbContext.AdminActionHistoryDetails on entry.Id equals details.HistoryId
        where entry.ParkingId == parkingId
            && (details.ActionKind == AdminActionKind.Close
                || details.ActionKind == AdminActionKind.Reopen
                || (details.ActionKind == null
                    && ((details.PreviousSpotStatus == SpotStatus.Free && details.NewSpotStatus == SpotStatus.Unavailable)
                        || (details.PreviousSpotStatus == SpotStatus.Unavailable && details.NewSpotStatus == SpotStatus.Free))))
        select new ClosingRow
        {
            HistoryId = entry.Id,
            SpotId = details.SpotId,
            At = entry.CreatedAt,
            IsActive = details.ActionKind == AdminActionKind.Reopen
                || (details.ActionKind == null && details.NewSpotStatus == SpotStatus.Free)
        };

    /// <summary>Строка смены закрытия места в запросе.</summary>
    private sealed class ClosingRow
    {
        public Guid HistoryId { get; init; }

        public Guid SpotId { get; init; }

        public DateTimeOffset At { get; init; }

        public bool IsActive { get; init; }
    }

    /// <summary>Переходы мест парковки: записи с деталями отметки и записи с деталями действия администратора.</summary>
    private IQueryable<TransitionRow> TransitionRows(Guid parkingId)
    {
        var occupancy =
            from entry in _parkMarkDbContext.HistoryEntries
            join details in _parkMarkDbContext.OccupancyEventHistoryDetails on entry.Id equals details.HistoryId
            where entry.ParkingId == parkingId
            select new TransitionRow
            {
                HistoryId = entry.Id,
                SpotId = details.SpotId,
                At = entry.CreatedAt,
                Previous = details.PreviousSpotStatus,
                New = details.NewSpotStatus
            };
        var admin =
            from entry in _parkMarkDbContext.HistoryEntries
            join details in _parkMarkDbContext.AdminActionHistoryDetails on entry.Id equals details.HistoryId
            where entry.ParkingId == parkingId
            select new TransitionRow
            {
                HistoryId = entry.Id,
                SpotId = details.SpotId,
                At = entry.CreatedAt,
                Previous = details.PreviousSpotStatus,
                New = details.NewSpotStatus
            };
        return occupancy.Concat(admin);
    }

    /// <summary>Строка перехода места в запросе: EF собирает объединение двух видов деталей в один тип.</summary>
    private sealed class TransitionRow
    {
        public Guid HistoryId { get; init; }

        public Guid SpotId { get; init; }

        public DateTimeOffset At { get; init; }

        public SpotStatus Previous { get; init; }

        public SpotStatus New { get; init; }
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
