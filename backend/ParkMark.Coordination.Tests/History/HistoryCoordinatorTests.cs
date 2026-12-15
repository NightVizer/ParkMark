using ParkMark.Coordination.History;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.History;

/// <summary>
/// Проверяет историю и аналитику администратора <see cref="IHistoryCoordinator"/>: поиск по истории с фильтрами и
/// постранично, детали записи, обезличенный показ записей старше срока хранения, отчёт о загрузке по этажам и
/// интервалам и отчёт по запросам брони.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed partial class HistoryCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = CoordinationTestHost.StartTime;

    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>
    /// Проверяет, что поиск, детали записи и оба отчёта доступны только администратору: <c>forbidden</c>, в том числе для
    /// несуществующей записи.
    /// </summary>
    [Fact]
    public async Task OnlyAdminSearchesHistoryAndBuildsReports()
    {
        var employee = await _host.RegisterAsync("EMP001");
        var window = new AnalyticsRange(Start, Start.AddHours(1));

        var search = await _host.SearchHistoryAsync(employee.Id);
        var details = await _host.GetHistoryDetailsAsync(employee.Id, Guid.NewGuid());
        var occupancy = await _host.GetOccupancyReportAsync(employee.Id, window);
        var requests = await _host.GetRequestReportAsync(employee.Id, window.From, window.To);

        Assert.Equal(CoordinationErrorCodes.Forbidden, search.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.Forbidden, details.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.Forbidden, occupancy.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.Forbidden, requests.Error?.Code);
    }

    /// <summary>
    /// Проверяет запись в поиске: новые первыми; время, действие, исход, вид деталей, место, статусы места до и после,
    /// инициатор и причина действия администратора.
    /// </summary>
    [Fact]
    public async Task SearchShowsEntriesNewestFirstWithSpotStatusesInitiatorAndReason()
    {
        var admin = await _host.RegisterAsync("ADM001", firstName: "Анна", lastName: "Админова");
        var employee = await _host.RegisterAsync("EMP001", firstName: "Пётр", lastName: "Петров");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(employee.Id, spotId);
        _host.SetTime(Start.AddMinutes(1));
        var release = await _host.AdminReleaseSpotAsync(admin.Id, spotId, doNotAskOwner: true);

        var items = await _host.HistoryItemsAsync(admin.Id);

        Assert.Equal([HistoryActionType.AdminCorrection, HistoryActionType.SpotOccupied], items.Select(item => item.ActionType));
        var released = items[0];
        Assert.Equal(release.Data!.HistoryId, released.Id);
        Assert.Equal(Start.AddMinutes(1), released.CreatedAt);
        Assert.Equal(HistoryStatus.Succeeded, released.Status);
        Assert.Equal(HistoryDetailKind.AdminAction, released.DetailKind);
        Assert.Equal(spotId, released.Spot!.SpotId);
        Assert.Equal("1-1", released.Spot.Number);
        Assert.Equal("1", released.Spot.FloorNumber);
        Assert.Equal(nameof(SpotStatus.Occupied), released.PreviousStatus);
        Assert.Equal(nameof(SpotStatus.Free), released.NewStatus);
        Assert.Equal(admin.Id, released.Initiator!.Id);
        Assert.Equal("Админова Анна", released.Initiator.FullName);
        Assert.Equal(TestAdminActions.Reason, released.Reason);
        var occupied = items[1];
        Assert.Equal(Start, occupied.CreatedAt);
        Assert.Equal(HistoryDetailKind.OccupancyEvent, occupied.DetailKind);
        Assert.Equal(spotId, occupied.Spot!.SpotId);
        Assert.Equal(nameof(SpotStatus.Free), occupied.PreviousStatus);
        Assert.Equal(nameof(SpotStatus.Occupied), occupied.NewStatus);
        Assert.Equal(employee.Id, occupied.Initiator!.Id);
        Assert.Null(occupied.Reason);
    }

    /// <summary>
    /// Проверяет фильтр периода: полуинтервал [from, to) — запись в момент <c>from</c> входит, в момент <c>to</c> — нет;
    /// любую границу можно не задавать.
    /// </summary>
    [Fact]
    public async Task SearchFiltersByPeriod()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var employee = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(employee.Id, spotId);
        _host.SetTime(Start.AddMinutes(1));
        await _host.ReleaseAsync(employee.Id, spotId);
        _host.SetTime(Start.AddMinutes(2));
        await _host.OccupyAsync(employee.Id, spotId);

        var between = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(From: Start.AddMinutes(1), To: Start.AddMinutes(2)));
        var since = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(From: Start.AddMinutes(1)));
        var until = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(To: Start.AddMinutes(1)));

        Assert.Equal([Start.AddMinutes(1)], between.Select(item => item.CreatedAt));
        Assert.Equal([Start.AddMinutes(2), Start.AddMinutes(1)], since.Select(item => item.CreatedAt));
        Assert.Equal([Start], until.Select(item => item.CreatedAt));
    }

    /// <summary>
    /// Проверяет фильтр этажа: записи о местах этажа и записи о бронях, назначенных на место этого этажа; записи о
    /// местах других этажей и отказ без брони не входят.
    /// </summary>
    [Fact]
    public async Task SearchFiltersByFloorIncludingBookingsAssignedThere()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var booker = await _host.RegisterAsync("EMP002");
        var refused = await _host.RegisterAsync("EMP003");
        await _host.CreateBookingAsync(refused.Id);
        var first = await _host.AddSpotAsync();
        var second = await _host.AddSpotAsync();
        var firstFloor = (await _host.OccupyAsync(occupant.Id, first)).Data!.Spot.FloorId;
        _host.SetTime(Start.AddMinutes(1));
        var booking = await _host.CreateAcceptedBookingAsync(booker.Id);
        _host.SetTime(Start.AddMinutes(2));
        var secondFloor = (await _host.ArriveAsync(booker.Id, booking.Id)).Data!.Spot.FloorId;

        var onFirst = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(FloorId: firstFloor));
        var onSecond = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(FloorId: secondFloor));

        Assert.Equal([HistoryActionType.SpotOccupied], onFirst.Select(item => item.ActionType));
        Assert.Equal(first, onFirst.Single().Spot!.SpotId);
        Assert.Contains(onSecond, item => item.ActionType == HistoryActionType.SpotOccupied);
        Assert.Contains(onSecond, item => item.ActionType == HistoryActionType.BookingCreated);
        Assert.Contains(onSecond, item => item.ActionType == HistoryActionType.BookingAssigned);
        Assert.All(onSecond, item => Assert.Equal(second, item.Spot?.SpotId));
        Assert.DoesNotContain(onSecond, item => item.Status == HistoryStatus.Rejected);
    }

    /// <summary>
    /// Проверяет строку поиска: по ФИО (без учёта регистра, все слова), ID сотрудника и номеру места; сотрудник находится
    /// и как инициатор, и как затронутый действием администратора.
    /// </summary>
    [Fact]
    public async Task SearchMatchesEmployeeNameIdOrSpotNumber()
    {
        var admin = await _host.RegisterAsync("ADM001", firstName: "Анна", lastName: "Админова");
        var petrov = await _host.RegisterAsync("EMP002", firstName: "Пётр", lastName: "Петров");
        var ivanov = await _host.RegisterAsync("EMP003", firstName: "Иван", lastName: "Иванов");
        var first = await _host.AddSpotAsync();
        var second = await _host.AddSpotAsync();
        await _host.OccupyAsync(petrov.Id, first);
        _host.SetTime(Start.AddMinutes(1));
        await _host.OccupyAsync(ivanov.Id, second);
        _host.SetTime(Start.AddMinutes(2));
        var release = await _host.AdminReleaseSpotAsync(admin.Id, second, doNotAskOwner: true);

        var byName = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(Search: "петров"));
        var byFullName = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(Search: "Петров Пётр"));
        var byEmployeeId = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(Search: "EMP003"));
        var bySpot = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(Search: "2-1"));
        var nobody = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(Search: "Сидоров"));

        Assert.Equal([Start], byName.Select(item => item.CreatedAt));
        Assert.Equal([Start], byFullName.Select(item => item.CreatedAt));
        Assert.Equal([Start.AddMinutes(2), Start.AddMinutes(1)], byEmployeeId.Select(item => item.CreatedAt));
        Assert.Equal(release.Data!.HistoryId, byEmployeeId[0].Id);
        Assert.Equal(byEmployeeId.Select(item => item.Id), bySpot.Select(item => item.Id));
        Assert.Empty(nobody);
    }

    /// <summary>
    /// Проверяет страницы поиска: по умолчанию 20 записей, больше 100 не отдаётся; курсор ведёт на следующую страницу,
    /// у последней его нет; размер меньше 1, испорченный курсор и перевёрнутый период — <c>validation_failed</c>.
    /// </summary>
    [Fact]
    public async Task SearchIsPagedWithDefaultAndMaximumSize()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var spotId = await _host.AddSpotAsync();
        var ids = await _host.AddAdminHistoryBatchAsync(spotId, 101);

        var byDefault = await _host.SearchHistoryAsync(admin.Id);
        var capped = await _host.SearchHistoryAsync(admin.Id, new HistoryQuery(Limit: 500));
        var last = await _host.SearchHistoryAsync(admin.Id, new HistoryQuery(Cursor: capped.Data!.NextCursor, Limit: 100));
        var zero = await _host.SearchHistoryAsync(admin.Id, new HistoryQuery(Limit: 0));
        var broken = await _host.SearchHistoryAsync(admin.Id, new HistoryQuery(Cursor: "испорчен"));
        var inverted = await _host.SearchHistoryAsync(admin.Id, new HistoryQuery(From: Start.AddMinutes(1), To: Start));

        Assert.Equal(ids.Reverse().Take(20), byDefault.Data!.Items.Select(item => item.Id));
        Assert.NotNull(byDefault.Data.NextCursor);
        Assert.Equal(ids.Reverse().Take(100), capped.Data.Items.Select(item => item.Id));
        Assert.Equal([ids[0]], last.Data!.Items.Select(item => item.Id));
        Assert.Null(last.Data.NextCursor);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, zero.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, broken.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, inverted.Error?.Code);
    }

    /// <summary>Проверяет, что строка поиска не попадает в журнал.</summary>
    [Fact]
    public async Task SearchStringIsNotLogged()
    {
        const string search = "Секретная строка поиска";
        var admin = await _host.RegisterAsync("ADM001");

        var result = await _host.SearchHistoryAsync(admin.Id, new HistoryQuery(Search: search));

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.DoesNotContain(_host.Log.Entries, entry => entry.Everything.Contains(search, StringComparison.Ordinal));
    }

    /// <summary>
    /// Проверяет, что запись старше пяти лет показывается обезличенной копией: без инициатора, затронутого сотрудника,
    /// ссылки на отметку и причины; место, статусы и время остаются. Свежая запись показывается полностью.
    /// </summary>
    [Fact]
    public async Task EntriesOlderThanFiveYearsAreShownAnonymized()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var owner = await _host.RegisterAsync("EMP001", firstName: "Пётр", lastName: "Петров");
        var spotId = await _host.AddSpotAsync();
        var longAgo = Start.AddYears(-5).AddDays(-1);
        _host.RewindTime(longAgo);
        await _host.OccupyAsync(owner.Id, spotId);
        var oldRelease = (await _host.AdminReleaseSpotAsync(admin.Id, spotId, doNotAskOwner: true)).Data!.HistoryId;
        _host.SetTime(Start);
        await _host.OccupyAsync(owner.Id, spotId);

        var items = await _host.HistoryItemsAsync(admin.Id);

        Assert.Equal([Start, longAgo, longAgo], items.Select(item => item.CreatedAt));
        var release = items.Single(item => item.Id == oldRelease);
        Assert.Null(release.Initiator);
        Assert.Null(release.Reason);
        Assert.Equal(spotId, release.Spot!.SpotId);
        Assert.Equal(nameof(SpotStatus.Occupied), release.PreviousStatus);
        Assert.Equal(nameof(SpotStatus.Free), release.NewStatus);
        var releaseDetails = await _host.HistoryDetailsAsync(admin.Id, oldRelease);
        Assert.True(releaseDetails.Anonymized);
        Assert.Null(releaseDetails.AffectedUser);
        Assert.Null(releaseDetails.Item.Initiator);
        var oldOccupy = items.Single(item => item.CreatedAt == longAgo && item.Id != oldRelease);
        var occupyDetails = await _host.HistoryDetailsAsync(admin.Id, oldOccupy.Id);
        Assert.True(occupyDetails.Anonymized);
        Assert.Null(occupyDetails.OccupancyEventId);
        Assert.Null(occupyDetails.AffectedUser);
        Assert.Null(oldOccupy.Initiator);
        var fresh = await _host.HistoryDetailsAsync(admin.Id, items[0].Id);
        Assert.False(fresh.Anonymized);
        Assert.Equal(owner.Id, fresh.Item.Initiator!.Id);
        Assert.Equal(owner.Id, fresh.AffectedUser!.Id);
        Assert.NotNull(fresh.OccupancyEventId);
    }

    /// <summary>
    /// Проверяет, что поиск по ФИО и ID сотрудника не находит обезличенные записи — иначе по ним восстанавливалась бы
    /// личность; по номеру места они находятся.
    /// </summary>
    [Fact]
    public async Task SearchByPersonSkipsAnonymizedEntries()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var owner = await _host.RegisterAsync("EMP001", firstName: "Пётр", lastName: "Петров");
        var spotId = await _host.AddSpotAsync();
        _host.RewindTime(Start.AddYears(-6));
        await _host.OccupyAsync(owner.Id, spotId);
        _host.SetTime(Start);
        await _host.ReleaseAsync(owner.Id, spotId);

        var byName = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(Search: "Петров"));
        var byEmployeeId = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(Search: "EMP001"));
        var bySpot = await _host.HistoryItemsAsync(admin.Id, new HistoryQuery(Search: "1-1"));

        Assert.Equal([Start], byName.Select(item => item.CreatedAt));
        Assert.Equal([Start], byEmployeeId.Select(item => item.CreatedAt));
        Assert.Equal([Start, Start.AddYears(-6)], bySpot.Select(item => item.CreatedAt));
    }

    /// <summary>
    /// Проверяет затронутого сотрудника по виду деталей: у действия администратора — прежний владелец места, у
    /// назначения — получатель; у брони — её владелец и ссылка на бронь; у отметки — её автор и ссылка на отметку.
    /// </summary>
    [Fact]
    public async Task DetailsShowAffectedUserByDetailKind()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var recipient = await _host.RegisterAsync("EMP002");
        var booker = await _host.RegisterAsync("EMP003");
        var released = await _host.AddSpotAsync();
        var assigned = await _host.AddSpotAsync();
        await _host.AddSpotAsync();
        var clientEventId = Guid.NewGuid();
        await _host.OccupyAsync(occupant.Id, released, clientEventId);
        _host.SetTime(Start.AddMinutes(1));
        var release = await _host.AdminReleaseSpotAsync(admin.Id, released, doNotAskOwner: true);
        _host.SetTime(Start.AddMinutes(2));
        var assign = await _host.AssignSpotAsync(admin.Id, assigned, recipient.Id);
        _host.SetTime(Start.AddMinutes(3));
        var booking = await _host.CreateAcceptedBookingAsync(booker.Id);
        var items = await _host.HistoryItemsAsync(admin.Id);
        var occupyId = items.Single(item => item.ActionType == HistoryActionType.SpotOccupied && item.Spot?.SpotId == released).Id;
        var bookingId = items.Single(item => item.ActionType == HistoryActionType.BookingCreated).Id;

        var releaseDetails = await _host.HistoryDetailsAsync(admin.Id, release.Data!.HistoryId);
        var assignDetails = await _host.HistoryDetailsAsync(admin.Id, assign.Data!.HistoryId);
        var bookingDetails = await _host.HistoryDetailsAsync(admin.Id, bookingId);
        var occupyDetails = await _host.HistoryDetailsAsync(admin.Id, occupyId);

        Assert.Equal(occupant.Id, releaseDetails.AffectedUser!.Id);
        Assert.Equal(admin.Id, releaseDetails.Item.Initiator!.Id);
        Assert.Null(releaseDetails.BookingId);
        Assert.False(releaseDetails.Anonymized);
        Assert.Equal(recipient.Id, assignDetails.AffectedUser!.Id);
        Assert.Equal(booker.Id, bookingDetails.AffectedUser!.Id);
        Assert.Equal(booking.Id, bookingDetails.BookingId);
        Assert.Null(bookingDetails.Item.Spot);
        Assert.Equal(nameof(BookingStatus.Active), bookingDetails.Item.NewStatus);
        Assert.Equal(occupant.Id, occupyDetails.AffectedUser!.Id);
        Assert.Equal((await _host.FindOccupancyEventAsync(clientEventId))!.Id, occupyDetails.OccupancyEventId);
    }

    /// <summary>
    /// Проверяет детали отказа без брони (код отказа, затронут отказанный сотрудник) и записей о конфликте: у конфликта —
    /// исход Conflict и ссылка на офлайн-действие, у решения администратора — ссылка на конфликт и причина.
    /// </summary>
    [Fact]
    public async Task DetailsShowRefusalCodeOfflineEventAndConflictLink()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var refused = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        var author = await _host.RegisterAsync("EMP003");
        await _host.CreateBookingAsync(refused.Id);
        var spotId = await _host.AddSpotAsync();
        _host.SetTime(Start.AddMinutes(1));
        await _host.OccupyAsync(occupant.Id, spotId);
        _host.SetTime(Start.AddMinutes(2));
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);
        _host.SetTime(Start.AddMinutes(3));
        var resolution = (await _host.ResolveConflictAsync(admin.Id, conflict.HistoryId)).Data!.Resolution!;
        var refusalId = (await _host.HistoryItemsAsync(admin.Id))
            .Single(item => item.ActionType == HistoryActionType.BookingCreated).Id;

        var refusal = await _host.HistoryDetailsAsync(admin.Id, refusalId);
        var detected = await _host.HistoryDetailsAsync(admin.Id, conflict.HistoryId);
        var resolved = await _host.HistoryDetailsAsync(admin.Id, resolution.HistoryId);

        Assert.Equal(HistoryStatus.Rejected, refusal.Item.Status);
        Assert.Equal(CoordinationErrorCodes.NoSpots, refusal.RefusalReasonCode);
        Assert.Null(refusal.BookingId);
        Assert.Equal(refused.Id, refusal.AffectedUser!.Id);
        Assert.Equal(HistoryActionType.OfflineConflictDetected, detected.Item.ActionType);
        Assert.Equal(HistoryStatus.Conflict, detected.Item.Status);
        Assert.Equal(author.Id, detected.AffectedUser!.Id);
        Assert.NotNull(detected.OccupancyEventId);
        Assert.Null(detected.ResolvesHistoryId);
        Assert.Equal(HistoryActionType.OfflineConflictResolved, resolved.Item.ActionType);
        Assert.Equal(conflict.HistoryId, resolved.ResolvesHistoryId);
        Assert.Equal(detected.OccupancyEventId, resolved.OccupancyEventId);
        Assert.Equal(TestOfflineActions.Reason, resolved.Item.Reason);
        Assert.Equal(admin.Id, resolved.Item.Initiator!.Id);
        Assert.Equal(author.Id, resolved.AffectedUser!.Id);
    }

    /// <summary>
    /// Проверяет, что детали несуществующей записи и записи другой парковки — <c>history_not_found</c>, как и в поиске,
    /// где записи другой парковки не видны.
    /// </summary>
    [Fact]
    public async Task UnknownOrOtherParkingEntryIsNotFound()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var otherParkingEntry = await _host.AddOtherParkingHistoryAsync();

        var unknown = await _host.GetHistoryDetailsAsync(admin.Id, Guid.NewGuid());
        var otherParking = await _host.GetHistoryDetailsAsync(admin.Id, otherParkingEntry);

        Assert.Equal(CoordinationErrorCodes.HistoryNotFound, unknown.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.HistoryNotFound, otherParking.Error?.Code);
        Assert.Empty(await _host.HistoryItemsAsync(admin.Id));
    }
}
