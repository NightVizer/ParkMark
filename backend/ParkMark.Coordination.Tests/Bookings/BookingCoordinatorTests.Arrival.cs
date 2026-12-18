using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Bookings;

public sealed partial class BookingCoordinatorTests
{
    /// <summary>
    /// Проверяет, что «Я приехал» назначает брони закреплённое место и занимает его: в ответе номер места и этаж,
    /// время назначения — время сценария; место на карте моё, а брони, ожидающей прибытия, больше нет.
    /// </summary>
    [Fact]
    public async Task ArrivalAssignsAndOccupiesHeldSpot()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(20));

        var result = await _host.ArriveAsync(user.Id, booking.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var arrival = result.Data!;
        Assert.Equal(booking.Id, arrival.BookingId);
        Assert.Equal(spotId, arrival.Spot.SpotId);
        Assert.Equal("1-1", arrival.Spot.Number);
        Assert.Equal("1", arrival.Spot.FloorNumber);
        Assert.Equal(SpotStatus.Occupied, arrival.Spot.Status);
        Assert.Equal(Start.AddMinutes(20), arrival.AssignedAt);
        Assert.True((await _host.GetSpotAsync(user.Id, spotId)).IsMine);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
    }

    /// <summary>
    /// Проверяет, что прибытие пишет в историю BookingAssigned (Active → Assigned) и SpotOccupied (Free → Occupied)
    /// от имени сотрудника, а прежнее задание срока снято: в срок первого часа обрабатывать нечего.
    /// </summary>
    [Fact]
    public async Task ArrivalRecordsAssignmentAndOccupationAndRemovesDeadline()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(20));

        await _host.ArriveAsync(user.Id, booking.Id);

        var assigned = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingAssigned, assigned.ActionType);
        Assert.Equal(HistoryStatus.Succeeded, assigned.Status);
        Assert.Equal(user.Id, assigned.InitiatorUserId);
        Assert.Equal(_host.ParkingId, assigned.ParkingId);
        Assert.Equal(Start.AddMinutes(20), assigned.CreatedAt);
        Assert.Equal(BookingStatus.Active, assigned.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.Assigned, assigned.BookingDetails.NewStatus);
        var occupied = Assert.Single(
            await _host.GetHistoryByInitiatorAsync(user.Id),
            entry => entry.ActionType == HistoryActionType.SpotOccupied);
        Assert.Equal(_host.ParkingId, occupied.ParkingId);
        Assert.Equal(Start.AddMinutes(20), occupied.CreatedAt);
        Assert.Equal(spotId, occupied.OccupancyDetails!.SpotId);
        Assert.Equal(SpotStatus.Free, occupied.OccupancyDetails.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Occupied, occupied.OccupancyDetails.NewSpotStatus);
        _host.SetTime(FirstDeadline);
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>
    /// Проверяет, что повторное «Я приехал» по уже назначенной брони возвращает то же назначение без новой записи
    /// истории, сигнала карты и уведомления.
    /// </summary>
    [Fact]
    public async Task RepeatedArrivalReturnsSameAssignmentWithoutRecordOrNotification()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(20));
        var first = (await _host.ArriveAsync(user.Id, booking.Id)).Data;
        var historyCount = (await _host.GetHistoryByInitiatorAsync(user.Id)).Count;
        var mapSignals = _host.MapUpdates.Updates.Count;
        _host.SetTime(Start.AddMinutes(30));

        var repeated = await _host.ArriveAsync(user.Id, booking.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, repeated.Outcome);
        Assert.NotNull(first);
        Assert.Equal(first, repeated.Data);
        Assert.Equal(historyCount, (await _host.GetHistoryByInitiatorAsync(user.Id)).Count);
        Assert.Equal(mapSignals, _host.MapUpdates.Updates.Count);
        Assert.Empty(_host.Pushes.Pushes);
    }

    /// <summary>
    /// Проверяет, что прибытие отправляет один сигнал «карта изменилась» с занятым местом.
    /// </summary>
    [Fact]
    public async Task ArrivalSendsOneMapSignalWithOccupiedSpot()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        var signalsBefore = _host.MapUpdates.Updates.Count;

        await _host.ArriveAsync(user.Id, booking.Id);

        var update = Assert.Single(_host.MapUpdates.Updates.Skip(signalsBefore));
        Assert.Equal(_host.ParkingId, update.ParkingId);
        Assert.Equal([spotId], update.SpotIds);
    }

    /// <summary>
    /// Проверяет, что повтор «Я приехал» по уже завершённой брони, как и по назначенной, возвращает сохранённое
    /// назначение без записи (правило прибытия бизнес-логики и контракт API: «повтор для уже реализованной брони»).
    /// Статус места в ответе — текущий.
    /// </summary>
    [Fact]
    public async Task RepeatedArrivalAfterCompletionReturnsSavedAssignment()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(20));
        var first = (await _host.ArriveAsync(user.Id, booking.Id)).Data!;
        _host.SetTime(Start.AddMinutes(40));
        await _host.ReleaseAsync(user.Id, spotId);
        var historyCount = (await _host.GetBookingHistoryAsync(booking.Id)).Count;

        var repeated = await _host.ArriveAsync(user.Id, booking.Id);

        Assert.Equal(first with { Spot = first.Spot with { Status = SpotStatus.Free } }, repeated.Data);
        Assert.Equal(historyCount, (await _host.GetBookingHistoryAsync(booking.Id)).Count);
    }

    /// <summary>
    /// Проверяет, что «Я приехал» доступно и в открытом окне ответа на предложение продления: место назначается,
    /// а задание конца окна снято.
    /// </summary>
    [Fact]
    public async Task ArrivalInOpenReplyWindowAssignsSpot()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(FirstDeadline.AddMinutes(5));

        var result = await _host.ArriveAsync(user.Id, booking.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var assigned = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingAssigned, assigned.ActionType);
        Assert.Equal(BookingStatus.ExtensionOffered, assigned.BookingDetails!.PreviousStatus);
        _host.SetTime(ReplyWindowEnd);
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>
    /// Проверяет, что «Я приехал» без подходящего места отменяет бронь «Мест нет»: ответ <c>no_spots</c> с запасным
    /// адресом, бронь окончена, в истории BookingCancelled, а владельцу пришло уведомление «Мест нет». Отмена
    /// сохраняется вместе с отказом. Чужое закрепление при этом не трогается.
    /// </summary>
    [Fact]
    public async Task ArrivalWithoutSpotCancelsBookingWithNoSpots()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var user = await _host.RegisterAsync("EMP002");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(holder.Id);
        _host.SetTime(Start.AddMinutes(1));
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(20));

        var result = await _host.ArriveAsync(user.Id, booking.Id);

        Assert.Equal(new ScenarioError(CoordinationErrorCodes.NoSpots, CoordinationTestHost.AlternativeAddress), result.Error);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        var cancelled = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCancelled, cancelled.ActionType);
        Assert.Equal(Start.AddMinutes(20), cancelled.CreatedAt);
        Assert.Equal(BookingStatus.Active, cancelled.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.Cancelled, cancelled.BookingDetails.NewStatus);
        var notification = await _host.SingleNotificationOfAsync(user.Id);
        Assert.Equal(NotificationType.BookingEnded, notification.Type);
        Assert.Equal("Мест нет", notification.Reason);
        await _host.ProcessDueRetriesAsync();
        Assert.Single(_host.PushesTo(user.Id));
        Assert.False((await _host.GetCurrentBookingAsync(holder.Id))!.IsVirtual);
    }

    /// <summary>
    /// Проверяет, что «Я приехал» после закрытого окна ответа сохраняет истечение и отвечает <c>booking_not_active</c>:
    /// место не назначено.
    /// </summary>
    [Fact]
    public async Task ArrivalAfterDeadlineSavesExpiryAndIsBookingNotActive()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.ArriveAsync(user.Id, booking.Id);

        Assert.Equal(CoordinationErrorCodes.BookingNotActive, result.Error?.Code);
        var expired = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingExpired, expired.ActionType);
        Assert.Null(expired.InitiatorUserId);
        Assert.Equal(ReplyWindowEnd, expired.CreatedAt);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        var spot = await _host.GetSpotAsync(user.Id, spotId);
        Assert.Equal(SpotStatus.Free, spot.Status);
        Assert.False(spot.IsMine);
    }

    /// <summary>Проверяет, что «Я приехал» по отменённой брони — <c>booking_not_active</c> без новой записи.</summary>
    [Fact]
    public async Task ArrivalOfCancelledBookingIsBookingNotActive()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        await _host.CancelBookingAsync(user.Id, booking.Id);

        var result = await _host.ArriveAsync(user.Id, booking.Id);

        Assert.Equal(CoordinationErrorCodes.BookingNotActive, result.Error?.Code);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingCancelled],
            (await _host.GetBookingHistoryAsync(booking.Id)).Select(entry => entry.ActionType));
    }

    /// <summary>Проверяет, что «Я приехал» по чужой или неизвестной брони — <c>booking_not_found</c>.</summary>
    [Fact]
    public async Task ArrivalOfForeignOrUnknownBookingIsBookingNotFound()
    {
        var owner = await _host.RegisterAsync("EMP001");
        var stranger = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(owner.Id);

        var foreign = await _host.ArriveAsync(stranger.Id, booking.Id);
        var unknown = await _host.ArriveAsync(owner.Id, Guid.NewGuid());

        Assert.Equal(CoordinationErrorCodes.BookingNotFound, foreign.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.BookingNotFound, unknown.Error?.Code);
        Assert.Equal(booking.Id, (await _host.GetCurrentBookingAsync(owner.Id))?.Id);
    }

    /// <summary>
    /// Проверяет, что если своё скрытое закрепление было на другом месте, то после прибытия это место получает
    /// виртуальная очередь. Сценарием такое закрепление (на месте, которое владельцу уже не подходит) не создать,
    /// поэтому брони готовятся через репозитории, как в тикете 04.
    /// </summary>
    [Fact]
    public async Task ArrivalOnAnotherSpotGivesFormerHoldToQueue()
    {
        var disabilitySpot = new ParkingSpot("A1", [SpotTag.Invalid]);
        var plainSpot = new ParkingSpot("A2");
        await using var host = await CoordinationTestHost.StartAsync(
            database, initialSpots: [disabilitySpot, plainSpot]);
        var user = await host.RegisterAsync("EMP001");
        var queued = await host.RegisterAsync("EMP002");
        await host.CallAsync<IAccountCoordinator, ScenarioResult>(accounts =>
            accounts.ChangeOwnTagAsync(queued.Id, UserTag.Disability, enable: true, CancellationToken.None));
        var bookingId = await host.AddBookingWithDeadlineAsync(
            user.Id, FirstDeadline, booking => booking.HoldSpot(disabilitySpot.Id));
        host.SetTime(Start.AddMinutes(1));
        await host.AddBookingWithDeadlineAsync(queued.Id, FirstDeadline.AddMinutes(1));
        host.SetTime(Start.AddMinutes(20));

        var result = await host.ArriveAsync(user.Id, bookingId);

        Assert.Equal(plainSpot.Id, result.Data?.Spot.SpotId);
        Assert.False((await host.GetCurrentBookingAsync(queued.Id))!.IsVirtual);
    }

    /// <summary>
    /// Проверяет, что если после «Я приехал» вместимость владельца другой брони стала 0, его бронь отменяется
    /// «Мест нет» с уведомлением; инициатора у этой отмены нет.
    /// </summary>
    [Fact]
    public async Task ArrivalThatLeavesOtherOwnerWithoutCapacityCancelsTheirBooking()
    {
        var arriving = await _host.RegisterAsync("EMP001");
        var waiting = await _host.RegisterAsync("EMP002");
        await _host.AddPushSubscriptionAsync(waiting.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(arriving.Id);
        _host.SetTime(Start.AddMinutes(1));
        var waitingBooking = await _host.CreateAcceptedBookingAsync(waiting.Id);
        _host.SetTime(Start.AddMinutes(20));

        var result = await _host.ArriveAsync(arriving.Id, booking.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Null(await _host.GetCurrentBookingAsync(waiting.Id));
        var cancelled = (await _host.GetBookingHistoryAsync(waitingBooking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCancelled, cancelled.ActionType);
        Assert.Null(cancelled.InitiatorUserId);
        Assert.Equal("Мест нет", (await _host.SingleNotificationOfAsync(waiting.Id)).Reason);
        await _host.ProcessDueRetriesAsync();
        Assert.Single(_host.PushesTo(waiting.Id));
    }
}
