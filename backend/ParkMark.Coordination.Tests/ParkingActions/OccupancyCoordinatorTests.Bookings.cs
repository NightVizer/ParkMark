using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Последствия «Занял» и «Освободить» для броней: отмена своей брони, вытеснение чужого скрытого закрепления,
/// отмена брони при вместимости 0, завершение назначенной брони и продвижение виртуальной очереди.
/// </summary>
public sealed partial class OccupancyCoordinatorTests
{
    private static readonly DateTimeOffset Start = CoordinationTestHost.StartTime;

    /// <summary>Срок первого часа брони, созданной в начале теста.</summary>
    private static readonly DateTimeOffset FirstDeadline = Start.AddHours(1);

    /// <summary>Конец окна ответа брони, созданной в начале теста: срок первого часа плюс 10 минут.</summary>
    private static readonly DateTimeOffset ReplyWindowEnd = FirstDeadline.AddMinutes(10);

    /// <summary>
    /// Проверяет, что «Занял» при своей брони отменяет её без уведомления: в истории BookingCancelled от имени
    /// сотрудника, срок отменённой брони уже ничего не обрабатывает, место занято им.
    /// </summary>
    [Fact]
    public async Task OccupyingWithOwnBookingCancelsItWithoutNotification()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(10));

        var result = await _host.OccupyAsync(user.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.True((await _host.GetSpotAsync(user.Id, spotId)).IsMine);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        var cancelled = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCancelled, cancelled.ActionType);
        Assert.Equal(user.Id, cancelled.InitiatorUserId);
        Assert.Equal(Start.AddMinutes(10), cancelled.CreatedAt);
        Assert.Equal(BookingStatus.Active, cancelled.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.Cancelled, cancelled.BookingDetails.NewStatus);
        Assert.Empty(await _host.NotificationsOfAsync(user.Id));
        Assert.Empty(_host.Pushes.Pushes);
        _host.SetTime(FirstDeadline);
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>
    /// Проверяет, что «Занял» при своей брони, истёкшей к этому моменту (окно ответа закрыто, а срок ещё не обработан),
    /// сохраняет истечение, а не отмену: запись BookingExpired без инициатора и уведомление об истечении.
    /// </summary>
    [Fact]
    public async Task OccupyingWithOwnExpiredBookingSavesExpiry()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(FirstDeadline.AddMinutes(10));

        var result = await _host.OccupyAsync(user.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var ended = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingExpired, ended.ActionType);
        Assert.Null(ended.InitiatorUserId);
        Assert.Equal(FirstDeadline.AddMinutes(10), ended.CreatedAt);
        Assert.Equal(
            [NotificationType.BookingEnded, NotificationType.BookingExtensionOffered],
            (await _host.NotificationsOfAsync(user.Id)).Select(notification => notification.Type));
    }

    /// <summary>
    /// Проверяет, что «Занял» другого места при своей брони со скрытым закреплением отдаёт закреплённое место первой
    /// брони виртуальной очереди.
    /// </summary>
    [Fact]
    public async Task OccupyingAnotherSpotWithOwnHeldBookingGivesHeldSpotToQueue()
    {
        var user = await _host.RegisterAsync("EMP001");
        var queued = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(1));
        Assert.True((await _host.CreateAcceptedBookingAsync(queued.Id)).IsVirtual);
        var otherSpotId = await _host.AddSpotAsync();

        await _host.OccupyAsync(user.Id, otherSpotId);

        Assert.False((await _host.GetCurrentBookingAsync(queued.Id))!.IsVirtual);
    }

    /// <summary>
    /// Проверяет, что «Занял» на месте чужого скрытого закрепления переносит ту бронь на другое подходящее
    /// незакреплённое место: бронь не становится виртуальной, её статус не меняется, в историю это не пишется,
    /// представление брони показывает новое место, и оно уже закреплено — следующая бронь уходит в очередь.
    /// </summary>
    [Fact]
    public async Task OccupyingSpotHeldByOtherBookingMovesHoldToAnotherSpot()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        var newcomer = await _host.RegisterAsync("EMP003");
        await _host.AddPushSubscriptionAsync(holder.Id);
        var heldSpotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(holder.Id);
        var otherSpotId = await _host.AddSpotAsync();
        _host.SetTime(Start.AddMinutes(10));

        var result = await _host.OccupyAsync(occupant.Id, heldSpotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var current = await _host.GetCurrentBookingAsync(holder.Id);
        Assert.Equal(booking with { HeldSpot = null }, current! with { HeldSpot = null });
        Assert.Equal(otherSpotId, current.HeldSpot!.SpotId);
        Assert.Single(await _host.GetBookingHistoryAsync(booking.Id));
        Assert.Empty(_host.PushesTo(holder.Id));
        Assert.True((await _host.CreateAcceptedBookingAsync(newcomer.Id)).IsVirtual);
    }

    /// <summary>
    /// Проверяет, что вытесненная бронь без свободного незакреплённого места уходит в виртуальную очередь: скрытое
    /// закрепление снимается без смены статуса (ожидание ответа о продлении остаётся), время создания и срок
    /// стадии сохраняются, в историю ничего не пишется. Когда место освобождается, бронь снова получает закрепление.
    /// </summary>
    [Fact]
    public async Task OccupyingHeldSpotWithoutFreeSpotMovesBookingToVirtualQueue()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var occupant = await _host.RegisterAsync("EMP003");
        var heldSpotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(holder.Id);
        await _host.AddSpotAsync();
        var otherBooking = await _host.CreateAcceptedBookingAsync(other.Id);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        var offered = await _host.GetCurrentBookingAsync(holder.Id);
        _host.SetTime(FirstDeadline.AddMinutes(2));

        await _host.OccupyAsync(occupant.Id, heldSpotId);

        var moved = await _host.GetCurrentBookingAsync(holder.Id);
        Assert.NotNull(moved);
        Assert.True(moved.IsVirtual);
        Assert.Equal(CoordinationTestHost.AlternativeAddress, moved.AlternativeAddress);
        Assert.Equal(BookingStatus.ExtensionOffered, moved.Status);
        Assert.True(moved.ExtensionOffered);
        Assert.Equal(Start, moved.CreatedAt);
        Assert.Equal(offered!.DeadlineAt, moved.DeadlineAt);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExtensionOffered],
            (await _host.GetBookingHistoryAsync(booking.Id)).Select(entry => entry.ActionType));

        await _host.CancelBookingAsync(other.Id, otherBooking.Id);

        Assert.False((await _host.GetCurrentBookingAsync(holder.Id))!.IsVirtual);
    }

    /// <summary>
    /// Проверяет, что если после «Занял» вместимость владельца брони стала 0, его бронь отменяется «Мест нет»
    /// с уведомлением; инициатора у этой отмены нет.
    /// </summary>
    [Fact]
    public async Task OccupyingThatLeavesBookingOwnerWithoutCapacityCancelsBookingWithNoSpots()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        await _host.AddPushSubscriptionAsync(holder.Id);
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(holder.Id);
        _host.SetTime(Start.AddMinutes(10));

        await _host.OccupyAsync(occupant.Id, spotId);

        Assert.Null(await _host.GetCurrentBookingAsync(holder.Id));
        var cancelled = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCancelled, cancelled.ActionType);
        Assert.Null(cancelled.InitiatorUserId);
        Assert.Equal(Start.AddMinutes(10), cancelled.CreatedAt);
        var notification = await _host.SingleNotificationOfAsync(holder.Id);
        Assert.Equal(NotificationType.BookingEnded, notification.Type);
        Assert.Equal("Мест нет", notification.Reason);
        await _host.ProcessDueRetriesAsync();
        Assert.Single(_host.PushesTo(holder.Id));
        _host.SetTime(FirstDeadline);
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>
    /// Проверяет, что «Освободить» место назначенной брони завершает её: в истории BookingCompleted (Assigned →
    /// Completed) от имени сотрудника — это завершение, а не отмена, и уведомления нет.
    /// </summary>
    [Fact]
    public async Task ReleasingSpotOfAssignedBookingCompletesBooking()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(20));
        await _host.ArriveAsync(user.Id, booking.Id);
        _host.SetTime(Start.AddMinutes(40));

        var result = await _host.ReleaseAsync(user.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var completed = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCompleted, completed.ActionType);
        Assert.Equal(user.Id, completed.InitiatorUserId);
        Assert.Equal(Start.AddMinutes(40), completed.CreatedAt);
        Assert.Equal(BookingStatus.Assigned, completed.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.Completed, completed.BookingDetails.NewStatus);
        Assert.Empty(_host.Pushes.Pushes);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, spotId)).Status);
    }

    /// <summary>
    /// Проверяет, что «Освободить» места назначенной брони отправляет один сигнал «карта изменилась» с освобождённым
    /// местом, хотя бронь при этом завершается.
    /// </summary>
    [Fact]
    public async Task ReleasingSpotOfAssignedBookingSendsOneMapSignal()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        await _host.ArriveAsync(user.Id, booking.Id);
        var signalsBefore = _host.MapUpdates.Updates.Count;

        await _host.ReleaseAsync(user.Id, spotId);

        var update = Assert.Single(_host.MapUpdates.Updates.Skip(signalsBefore));
        Assert.Equal([spotId], update.SpotIds);
    }

    /// <summary>
    /// Проверяет, что освобождённое место получает первая подходящая бронь виртуальной очереди, а следующая остаётся
    /// в очереди.
    /// </summary>
    [Fact]
    public async Task ReleasedSpotGoesToFirstVirtualBooking()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        var first = await _host.RegisterAsync("EMP003");
        var second = await _host.RegisterAsync("EMP004");
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(holder.Id);
        var occupiedSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupiedSpotId);
        _host.SetTime(Start.AddMinutes(1));
        Assert.True((await _host.CreateAcceptedBookingAsync(first.Id)).IsVirtual);
        _host.SetTime(Start.AddMinutes(2));
        Assert.True((await _host.CreateAcceptedBookingAsync(second.Id)).IsVirtual);

        await _host.ReleaseAsync(occupant.Id, occupiedSpotId);

        Assert.False((await _host.GetCurrentBookingAsync(first.Id))!.IsVirtual);
        Assert.True((await _host.GetCurrentBookingAsync(second.Id))!.IsVirtual);
    }
}
