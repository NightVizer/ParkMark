using Microsoft.Extensions.Options;
using ParkMark.BusinessLogic.Analytics;
using ParkMark.BusinessLogic.History;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.History;

/// <summary>
/// История и аналитика администратора; чтение без транзакции. Запись старше срока хранения показывается обезличенной
/// копией по правилу срока хранения. Строка поиска не журналируется.
/// </summary>
internal sealed class HistoryCoordinator(
    IHistoryRepository history,
    IUserRepository users,
    IBookingRepository bookings,
    IOccupancyEventRepository events,
    ParkingSnapshotReader snapshots,
    AccessGuard guard,
    IHistoryRetentionRules retention,
    IAnalyticsRules analytics,
    IOptions<CoordinationOptions> options,
    TimeProvider time) : IHistoryCoordinator
{

    /// <inheritdoc />
    public async Task<ScenarioResult<PageView<HistoryItemView>>> SearchAsync(
        Guid adminId,
        HistoryQuery query,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (await guard.FindAdminAsync(adminId, ct) is null)
            return ScenarioResult<PageView<HistoryItemView>>.Fail(CoordinationErrorCodes.Forbidden);

        var limit = query.Limit ?? options.Value.DefaultPageLimit;
        if (limit < 1 || query.From > query.To)
            return ScenarioResult<PageView<HistoryItemView>>.Fail(CoordinationErrorCodes.ValidationFailed);

        var now = time.GetUtcNow();
        var filter = new HistorySearchFilter(
            options.Value.ParkingId,
            retention.AnonymizedUpTo(now),
            query.From,
            query.To,
            query.FloorId,
            query.Search);
        RepositoryPage<HistoryEntry> page;
        try
        {
            page = await history.SearchAsync(filter, query.Cursor, Math.Min(limit, options.Value.MaxPageLimit), ct);
        }
        catch (ArgumentException e) when (e.ParamName == "cursor")
        {
            return ScenarioResult<PageView<HistoryItemView>>.Fail(CoordinationErrorCodes.ValidationFailed);
        }

        var snapshot = await snapshots.ReadAsync(ct);
        var lookups = new Lookups(users, bookings);
        var items = new List<HistoryItemView>(page.Items.Count);
        foreach (var entry in page.Items)
            items.Add(await ToItemViewAsync(Present(entry, now).Shown, snapshot, lookups, ct));
        return ScenarioResult<PageView<HistoryItemView>>.Ok(new PageView<HistoryItemView>(items, page.NextCursor));
    }

    /// <inheritdoc />
    public async Task<ScenarioResult<HistoryDetailsView>> GetAsync(Guid adminId, Guid historyId, CancellationToken ct)
    {
        if (await guard.FindAdminAsync(adminId, ct) is null)
            return ScenarioResult<HistoryDetailsView>.Fail(CoordinationErrorCodes.Forbidden);

        // Как и в поиске, видны только записи парковки MVP.
        var entry = await history.GetByIdAsync(historyId, ct);
        if (entry is null || entry.ParkingId != options.Value.ParkingId)
            return ScenarioResult<HistoryDetailsView>.Fail(CoordinationErrorCodes.HistoryNotFound);

        var (shown, anonymized) = Present(entry, time.GetUtcNow());
        var snapshot = await snapshots.ReadAsync(ct);
        var lookups = new Lookups(users, bookings);
        var item = await ToItemViewAsync(shown, snapshot, lookups, ct);
        var affected = await AffectedUserIdAsync(shown, lookups, ct) is { } affectedId
            ? await lookups.UserAsync(affectedId, ct)
            : null;
        return ScenarioResult<HistoryDetailsView>.Ok(new HistoryDetailsView(
            item,
            affected is null ? null : UserNames.Summary(affected),
            shown.BookingDetails?.BookingId,
            shown.BookingDetails?.RefusalReasonCode,
            shown.OccupancyDetails?.OccupancyEventId,
            shown.OccupancyDetails?.ResolvesHistoryId,
            anonymized));
    }

    /// <inheritdoc />
    public async Task<ScenarioResult<OccupancyAnalyticsView>> GetOccupancyAsync(
        Guid adminId,
        AnalyticsRange range,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(range);

        if (await guard.FindAdminAsync(adminId, ct) is null)
            return ScenarioResult<OccupancyAnalyticsView>.Fail(CoordinationErrorCodes.Forbidden);

        var window = new AnalyticsWindow(range.From, range.To);
        var bucket = TimeSpan.FromMinutes(range.BucketMinutes ?? options.Value.DefaultBucketMinutes);
        // Окно и интервал проверяет правило — до построения срезов: для неверного окна их не построить.
        if (analytics.CalculateOccupancy(window, bucket, []).Outcome == AnalyticsRuleOutcome.InvalidWindow)
            return ScenarioResult<OccupancyAnalyticsView>.Fail(CoordinationErrorCodes.ValidationFailed);
        if (BucketCount(range, bucket) > AnalyticsRange.MaxBuckets)
            return ScenarioResult<OccupancyAnalyticsView>.Fail(new ScenarioError(
                CoordinationErrorCodes.ValidationFailed, Field: AnalyticsRange.BucketField));

        var snapshot = await snapshots.ReadAsync(ct);
        var report = analytics.CalculateOccupancy(
            window, bucket, await BuildFloorSnapshotsAsync(snapshot.Parking, range, bucket, ct));

        var load = report.Load.ToLookup(sample => sample.FloorId);
        var floors = snapshot.Parking.Floors
            .Select(floor => new FloorLoadView(
                floor.Id,
                floor.Number,
                load[floor.Id]
                    .Select(sample => new LoadBucketView(sample.BucketStart, sample.Occupied, sample.Available))
                    .ToArray()))
            .ToArray();
        return ScenarioResult<OccupancyAnalyticsView>.Ok(new OccupancyAnalyticsView(floors));
    }

    /// <inheritdoc />
    public async Task<ScenarioResult<RequestAnalyticsView>> GetRequestsAsync(
        Guid adminId,
        AnalyticsRange range,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(range);

        if (await guard.FindAdminAsync(adminId, ct) is null)
            return ScenarioResult<RequestAnalyticsView>.Fail(CoordinationErrorCodes.Forbidden);

        // Отказы без брони отбираются по парковке записи истории; неверное окно отклоняет правило.
        var entries = await history.GetByActionAsync(
            options.Value.ParkingId, HistoryActionType.BookingCreated, range.From, range.To, ct);
        var report = analytics.CalculateRequests(new AnalyticsWindow(range.From, range.To), entries);
        return report.Outcome == AnalyticsRuleOutcome.InvalidWindow
            ? ScenarioResult<RequestAnalyticsView>.Fail(CoordinationErrorCodes.ValidationFailed)
            : ScenarioResult<RequestAnalyticsView>.Ok(new RequestAnalyticsView(report.Succeeded, report.RefusedNoSpots));
    }

    /// <summary>Число интервалов окна — начал From + k·bucket &lt; To; окно непустое, шаг положителен.</summary>
    private static long BucketCount(AnalyticsRange range, TimeSpan bucket)
    {
        var length = (range.To - range.From).Ticks;
        return length / bucket.Ticks + (length % bucket.Ticks == 0 ? 0 : 1);
    }

    /// <summary>
    /// Срезы этажей на начала интервалов From + k·bucket &lt; To. Место, созданное позже начала интервала, в срез не
    /// входит; место без времени создания (старые данные) входит во все срезы. Статус места — из истории его переходов,
    /// без истории — текущий. Закрытие места — из закрытий и открытий в истории действий администратора, без них —
    /// текущее.
    /// </summary>
    private async Task<IReadOnlyList<FloorOccupancySnapshot>> BuildFloorSnapshotsAsync(
        Parking parking,
        AnalyticsRange range,
        TimeSpan bucket,
        CancellationToken ct)
    {
        var timelines = SpotStatusTimeline.Build(
            await history.GetSpotTransitionsAsync(parking.Id, range.From, range.To, ct));
        var availability = SpotAvailabilityTimeline.Build(
            await history.GetSpotAvailabilityChangesAsync(parking.Id, range.From, range.To, ct));
        var starts = new List<DateTimeOffset>();
        for (var start = range.From; ; start += bucket)
        {
            starts.Add(start);
            if (range.To - start <= bucket)
                break;
        }

        return parking.Floors
            .SelectMany(floor => starts.Select(start => new FloorOccupancySnapshot(
                floor.Id,
                start,
                floor.Spots
                    .Where(spot => spot.CreatedAt is not { } createdAt || createdAt <= start)
                    .Select(spot => new SpotLoadFacts(
                        spot.Id,
                        timelines.TryGetValue(spot.Id, out var timeline) ? timeline.StatusAt(start) : spot.Status,
                        availability.TryGetValue(spot.Id, out var changes) ? changes.IsActiveAt(start) : spot.IsActive))
                    .ToArray())))
            .ToArray();
    }

    /// <summary>Запись для показа: старше срока хранения — обезличенная копия.</summary>
    private (HistoryEntry Shown, bool Anonymized) Present(HistoryEntry entry, DateTimeOffset now)
    {
        var decision = retention.Anonymize(entry, now);
        return decision.Outcome == AnonymizationOutcome.Anonymize
            ? (decision.AnonymizedEntry!, true)
            : (entry, false);
    }

    private static async Task<HistoryItemView> ToItemViewAsync(
        HistoryEntry entry,
        ParkingSnapshot snapshot,
        Lookups lookups,
        CancellationToken ct)
    {
        var (spotId, previous, next, reason) = entry switch
        {
            { BookingDetails: { } booking } => (
                booking.BookingId is { } bookingId ? (await lookups.BookingAsync(bookingId, ct))?.AssignedSpotId : null,
                booking.PreviousStatus?.ToString(),
                booking.NewStatus?.ToString(),
                (string?)null),
            { OccupancyDetails: { } occupancy } => (
                occupancy.SpotId,
                occupancy.PreviousSpotStatus.ToString(),
                occupancy.NewSpotStatus.ToString(),
                occupancy.ResolutionReason),
            { AdminDetails: { } admin } => (
                (Guid?)admin.SpotId,
                admin.PreviousSpotStatus.ToString(),
                admin.NewSpotStatus.ToString(),
                admin.Reason),
            _ => throw new InvalidOperationException($"У записи истории {entry.Id} нет деталей.")
        };
        var spot = spotId is { } id ? snapshot.FindSpot(id) : null;
        var initiator = entry.InitiatorUserId is { } initiatorId ? await lookups.UserAsync(initiatorId, ct) : null;
        return new HistoryItemView(
            entry.Id,
            entry.CreatedAt,
            entry.ActionType,
            entry.Status,
            entry.DetailKind,
            spot is null ? null : snapshot.RefOf(spot),
            previous,
            next,
            initiator is null ? null : UserNames.Summary(initiator),
            reason);
    }

    /// <summary>
    /// Затронутый сотрудник по виду деталей: у действия администратора — из деталей; у брони — её владелец, без брони
    /// (отказ) — инициатор; у отметки — её автор, без отметки — инициатор.
    /// </summary>
    private async Task<Guid?> AffectedUserIdAsync(HistoryEntry entry, Lookups lookups, CancellationToken ct) => entry switch
    {
        { AdminDetails: { } admin } => admin.AffectedUserId,
        { BookingDetails.BookingId: { } bookingId } => (await lookups.BookingAsync(bookingId, ct))?.UserId,
        { OccupancyDetails.OccupancyEventId: { } eventId } => (await events.GetByIdAsync(eventId, ct))?.UserId,
        _ => entry.InitiatorUserId
    };

    /// <summary>Пользователи и брони, уже прочитанные одним вызовом: у записей страницы они часто повторяются.</summary>
    private sealed class Lookups(IUserRepository users, IBookingRepository bookings)
    {
        private readonly Dictionary<Guid, User?> _users = [];
        private readonly Dictionary<Guid, Booking?> _bookings = [];

        public async Task<User?> UserAsync(Guid userId, CancellationToken ct)
        {
            if (!_users.TryGetValue(userId, out var user))
                _users[userId] = user = await users.GetByIdAsync(userId, ct);
            return user;
        }

        public async Task<Booking?> BookingAsync(Guid bookingId, CancellationToken ct)
        {
            if (!_bookings.TryGetValue(bookingId, out var booking))
                _bookings[bookingId] = booking = await bookings.GetByIdAsync(bookingId, ct);
            return booking;
        }
    }
}
