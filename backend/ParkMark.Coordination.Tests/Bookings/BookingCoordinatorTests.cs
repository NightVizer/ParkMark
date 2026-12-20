using ParkMark.Coordination.Bookings;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Bookings;

/// <summary>
/// Проверяет бронь через <see cref="IBookingCoordinator"/>: создание и отказы, текущую бронь, отмену, сроки,
/// продление и «Я приехал». Последствия «Занял» и «Освободить» для броней — в тестах занятия.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed partial class BookingCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    /// <summary>Начало теста: 09:00 по Москве.</summary>
    private static readonly DateTimeOffset Start = CoordinationTestHost.StartTime;

    /// <summary>Срок первого часа брони, созданной в начале теста.</summary>
    private static readonly DateTimeOffset FirstDeadline = Start.AddHours(1);

    /// <summary>Конец окна ответа на предложение продления брони, созданной в начале теста.</summary>
    private static readonly DateTimeOffset ReplyWindowEnd = FirstDeadline.AddMinutes(10);

    /// <summary>Полночь парковки (Москва) в день теста.</summary>
    private static readonly DateTimeOffset Midnight = new(2026, 12, 14, 21, 0, 0, TimeSpan.Zero);

    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>
    /// Проверяет, что бронь при свободном месте принимается со скрытым закреплением: она не виртуальная, создана во
    /// время сценария, срок — первый час; запасного адреса у неё нет, а место на карте забронировано, но остаётся
    /// свободным и подходящим.
    /// </summary>
    [Fact]
    public async Task BookingWithFreeSpotIsAcceptedWithHiddenHold()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();

        var result = await _host.CreateBookingAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var booking = result.Data!;
        Assert.Equal(BookingStatus.Active, booking.Status);
        Assert.False(booking.IsVirtual);
        Assert.Null(booking.AlternativeAddress);
        Assert.False(booking.ExtensionOffered);
        Assert.Equal(Start, booking.CreatedAt);
        Assert.Equal(FirstDeadline, booking.DeadlineAt);
        var spot = await _host.GetSpotAsync(other.Id, spotId);
        Assert.Equal(SpotStatus.Free, spot.Status);
        Assert.True(spot.IsBooked);
        Assert.True(spot.AvailableForMe);
    }

    /// <summary>
    /// Проверяет, что без свободного незакреплённого места бронь попадает в виртуальную очередь и получает запасной
    /// адрес.
    /// </summary>
    [Fact]
    public async Task BookingWithoutUnheldSpotGoesToVirtualQueue()
    {
        var first = await _host.RegisterAsync("EMP001");
        var second = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(first.Id);

        var result = await _host.CreateBookingAsync(second.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.True(result.Data!.IsVirtual);
        Assert.Equal(CoordinationTestHost.AlternativeAddress, result.Data.AlternativeAddress);
        Assert.Equal(FirstDeadline, result.Data.DeadlineAt);
    }

    /// <summary>Проверяет, что при вместимости N = 0 бронь отклоняется «Мест нет» с запасным адресом.</summary>
    [Fact]
    public async Task BookingWithZeroCapacityIsRefusedWithNoSpotsAndAlternativeAddress()
    {
        var user = await _host.RegisterAsync("EMP001");

        var result = await _host.CreateBookingAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(new ScenarioError(CoordinationErrorCodes.NoSpots, CoordinationTestHost.AlternativeAddress), result.Error);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
    }

    /// <summary>
    /// Проверяет личный лимит N + 5: при одном месте шесть броней принимаются (одна с закреплением и пять в очереди),
    /// седьмая получает «Мест нет».
    /// </summary>
    [Fact]
    public async Task BookingBeyondPersonalLimitIsRefusedWithNoSpots()
    {
        await _host.AddSpotAsync();
        for (var n = 1; n <= 6; n++)
            await _host.CreateAcceptedBookingAsync((await _host.RegisterAsync($"EMP{n:000}")).Id);
        var seventh = await _host.RegisterAsync("EMP007");

        var result = await _host.CreateBookingAsync(seventh.Id);

        Assert.Equal(CoordinationErrorCodes.NoSpots, result.Error?.Code);
        Assert.Equal(CoordinationTestHost.AlternativeAddress, result.Error?.AlternativeAddress);
    }

    /// <summary>Проверяет, что вторая бронь при уже действующей отклоняется как <c>booking_already_active</c>.</summary>
    [Fact]
    public async Task SecondBookingIsRefusedAsAlreadyActive()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var first = await _host.CreateAcceptedBookingAsync(user.Id);

        var result = await _host.CreateBookingAsync(user.Id);

        Assert.Equal(CoordinationErrorCodes.BookingAlreadyActive, result.Error?.Code);
        Assert.Null(result.Error?.AlternativeAddress);
        Assert.Equal(first.Id, (await _host.GetCurrentBookingAsync(user.Id))?.Id);
    }

    /// <summary>Проверяет, что бронь сотрудника, который уже занимает место, отклоняется как <c>already_occupying</c>.</summary>
    [Fact]
    public async Task BookingWhileOccupyingIsRefusedAsAlreadyOccupying()
    {
        var user = await _host.RegisterAsync("EMP001");
        var occupied = await _host.AddSpotAsync();
        await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, occupied);

        var result = await _host.CreateBookingAsync(user.Id);

        Assert.Equal(CoordinationErrorCodes.AlreadyOccupying, result.Error?.Code);
    }

    /// <summary>
    /// Проверяет, что каждый отказ в создании брони сохраняется в истории как отказ без брони: BookingCreated
    /// с исходом Rejected, кодом отказа, парковкой, инициатором и временем сценария.
    /// </summary>
    [Fact]
    public async Task EveryRefusedBookingIsRecordedAsRefusalWithoutBooking()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.CreateBookingAsync(user.Id);
        await _host.AddSpotAsync();
        _host.SetTime(Start.AddMinutes(1));
        await _host.CreateAcceptedBookingAsync(user.Id);
        await _host.CreateBookingAsync(user.Id);
        var occupant = await _host.RegisterAsync("EMP002");
        await _host.OccupyAsync(occupant.Id, await _host.AddSpotAsync());
        _host.SetTime(Start.AddMinutes(2));
        await _host.CreateBookingAsync(occupant.Id);

        var refusals = (await _host.GetBookingRefusalsAsync(user.Id))
            .Concat(await _host.GetBookingRefusalsAsync(occupant.Id))
            .ToArray();

        Assert.Equal(
            [CoordinationErrorCodes.NoSpots, CoordinationErrorCodes.BookingAlreadyActive, CoordinationErrorCodes.AlreadyOccupying],
            refusals.Select(entry => entry.BookingDetails?.RefusalReasonCode));
        Assert.All(refusals, entry =>
        {
            Assert.Equal(_host.ParkingId, entry.ParkingId);
            Assert.Null(entry.BookingDetails!.BookingId);
        });
        Assert.Equal([user.Id, user.Id, occupant.Id], refusals.Select(entry => entry.InitiatorUserId!.Value));
        Assert.Equal([Start, Start.AddMinutes(1), Start.AddMinutes(2)], refusals.Select(entry => entry.CreatedAt));
    }

    /// <summary>Проверяет, что принятая бронь записывается в историю как BookingCreated: новая бронь в статусе Active.</summary>
    [Fact]
    public async Task AcceptedBookingIsRecordedInHistory()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();

        var booking = await _host.CreateAcceptedBookingAsync(user.Id);

        var entry = Assert.Single(await _host.GetBookingHistoryAsync(booking.Id));
        Assert.Equal(HistoryActionType.BookingCreated, entry.ActionType);
        Assert.Equal(HistoryStatus.Succeeded, entry.Status);
        Assert.Equal(_host.ParkingId, entry.ParkingId);
        Assert.Equal(user.Id, entry.InitiatorUserId);
        Assert.Equal(Start, entry.CreatedAt);
        Assert.Null(entry.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.Active, entry.BookingDetails.NewStatus);
    }

    /// <summary>
    /// Проверяет, что у новой брони ровно одно ожидающее задание срока на срок первого часа: до срока проход
    /// обрабатывает только напоминание о нём, в срок — одно задание срока.
    /// </summary>
    [Fact]
    public async Task NewBookingHasExactlyOneDeadlineAtFirstHour()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(user.Id);

        _host.SetTime(FirstDeadline.AddSeconds(-1));
        var early = await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(FirstDeadline);
        var due = await _host.ProcessDueDeadlinesAsync();

        // До срока проход обрабатывает только напоминание о нём, срок — один раз и в свой момент.
        Assert.Equal(new DueRunReport(1, 0, 0), early);
        Assert.Equal(new DueRunReport(1, 0, 0), due);
        Assert.Equal(
            [NotificationType.BookingReminder, NotificationType.BookingExtensionOffered],
            (await _host.NotificationsOfAsync(user.Id))
                .OrderBy(notification => notification.CreatedAt)
                .Select(notification => notification.Type));
    }

    /// <summary>Проверяет, что срок первого часа не уходит дальше полуночи парковки.</summary>
    [Fact]
    public async Task FirstDeadlineIsCappedAtParkingMidnight()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        _host.SetTime(Midnight.AddMinutes(-30));

        var booking = await _host.CreateAcceptedBookingAsync(user.Id);

        Assert.Equal(Midnight, booking.DeadlineAt);
    }

    /// <summary>Проверяет, что текущей брони нет, пока сотрудник не бронировал.</summary>
    [Fact]
    public async Task CurrentBookingIsNullWithoutBooking()
    {
        var user = await _host.RegisterAsync("EMP001");

        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
    }

    /// <summary>Проверяет, что текущая бронь возвращается та же, что создана, со сроком первого часа.</summary>
    [Fact]
    public async Task CurrentBookingIsReturnedWithStageDeadline()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var created = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(5));

        var current = await _host.GetCurrentBookingAsync(user.Id);

        Assert.Equal(created, current);
    }

    /// <summary>Проверяет, что своя бронь видна на своей карте и не видна на чужой.</summary>
    [Fact]
    public async Task MapShowsMyBooking()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);

        var mine = (await _host.GetMapAsync(user.Id)).Data!.My.Booking;
        var others = (await _host.GetMapAsync(other.Id)).Data!.My.Booking;

        Assert.Equal(booking, mine);
        Assert.Null(others);
    }
}
