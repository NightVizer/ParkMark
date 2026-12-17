using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Перераспределение, пока «Запуск по времени» отстал (риск Р7): наступившие сроки ожидающих броней применяются до
/// перераспределения тем же путём, что задание срока. Просроченная бронь истекает, а не получает место или отмену
/// «Мест нет»; задание срока, пришедшее позже, ничего не меняет.
/// </summary>
public sealed partial class OccupancyCoordinatorTests
{
    /// <summary>Конец окна ответа брони, созданной в начале теста: срок первого часа плюс 10 минут.</summary>
    private static readonly DateTimeOffset ReplyWindowEnd = FirstDeadline.AddMinutes(10);

    /// <summary>
    /// Проверяет, что освобождённое место не уходит первой в очереди брони, срок которой прошёл: она истекает
    /// (история BookingExpired без инициатора, уведомление об окончании), а место получает живая бронь очереди.
    /// </summary>
    [Fact]
    public async Task ReleasedSpotSkipsOverdueQueuedBookingAndExpiresIt()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var holder = await _host.RegisterAsync("EMP002");
        var stale = await _host.RegisterAsync("EMP003");
        var live = await _host.RegisterAsync("EMP004");
        await _host.AddPushSubscriptionAsync(stale.Id);
        var occupiedSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupiedSpotId);
        await _host.AddSpotAsync();
        var (_, staleBooking) = await HolderAndOverdueQueueAsync(holder.Id, stale.Id, live.Id);

        await _host.ReleaseAsync(occupant.Id, occupiedSpotId);

        Assert.False((await _host.GetCurrentBookingAsync(live.Id))!.IsVirtual);
        await AssertExpiredWithoutDeadlineJobAsync(stale.Id, staleBooking.Id);
    }

    /// <summary>
    /// Проверяет то же при отмене брони со скрытым закреплением: снятое закрепление получает живая бронь очереди, а
    /// просроченная бронь, стоявшая в очереди раньше, истекает.
    /// </summary>
    [Fact]
    public async Task CancelledHoldSkipsOverdueQueuedBookingAndExpiresIt()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var holder = await _host.RegisterAsync("EMP002");
        var stale = await _host.RegisterAsync("EMP003");
        var live = await _host.RegisterAsync("EMP004");
        await _host.AddPushSubscriptionAsync(stale.Id);
        var occupiedSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupiedSpotId);
        await _host.AddSpotAsync();
        var (held, staleBooking) = await HolderAndOverdueQueueAsync(holder.Id, stale.Id, live.Id);

        await _host.CancelBookingAsync(holder.Id, held.Id);

        Assert.False((await _host.GetCurrentBookingAsync(live.Id))!.IsVirtual);
        await AssertExpiredWithoutDeadlineJobAsync(stale.Id, staleBooking.Id);
    }

    /// <summary>
    /// Проверяет, что «Занял», после которого у владельца просроченной брони вместимость стала 0, даёт истечение брони,
    /// а не отмену «Мест нет».
    /// </summary>
    [Fact]
    public async Task OccupyingLastSpotExpiresOverdueBookingInsteadOfNoSpots()
    {
        var stale = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        await _host.AddPushSubscriptionAsync(stale.Id);
        var spotId = await _host.AddSpotAsync();
        var staleBooking = await _host.CreateAcceptedBookingAsync(stale.Id);
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.OccupyAsync(occupant.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        await AssertExpiredWithoutDeadlineJobAsync(stale.Id, staleBooking.Id);
    }

    /// <summary>
    /// Проверяет, что «Занял» на месте, скрыто закреплённом за просроченной бронью, даёт её истечение, а не перенос
    /// закрепления на другое место.
    /// </summary>
    [Fact]
    public async Task OccupyingSpotHeldByOverdueBookingExpiresIt()
    {
        var stale = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        await _host.AddPushSubscriptionAsync(stale.Id);
        var heldSpotId = await _host.AddSpotAsync();
        var staleBooking = await _host.CreateAcceptedBookingAsync(stale.Id);
        await _host.AddSpotAsync();
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.OccupyAsync(occupant.Id, heldSpotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        await AssertExpiredWithoutDeadlineJobAsync(stale.Id, staleBooking.Id);
    }

    /// <summary>
    /// Проверяет, что наступившее предложение продления применяется перед перераспределением тем же путём, что задание
    /// срока: бронь очереди в открытом окне ответа получает предложение с push и освободившееся место, а задание срока,
    /// пришедшее позже, ничего не меняет и второго уведомления не шлёт.
    /// </summary>
    [Fact]
    public async Task ReleaseAppliesDueExtensionOfferOnceBeforeRebalance()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var holder = await _host.RegisterAsync("EMP002");
        var waiting = await _host.RegisterAsync("EMP003");
        await _host.AddPushSubscriptionAsync(waiting.Id);
        var occupiedSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupiedSpotId);
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(holder.Id);
        var booking = await _host.CreateAcceptedBookingAsync(waiting.Id);
        Assert.True(booking.IsVirtual);
        _host.SetTime(FirstDeadline.AddMinutes(3));

        await _host.ReleaseAsync(occupant.Id, occupiedSpotId);
        var lateJob = await _host.ProcessDueDeadlinesAsync();

        var current = (await _host.GetCurrentBookingAsync(waiting.Id))!;
        Assert.False(current.IsVirtual);
        Assert.True(current.ExtensionOffered);
        Assert.Equal(ReplyWindowEnd, current.DeadlineAt);
        Assert.Equal(new DueRunReport(0, 0, 0), lateJob);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExtensionOffered],
            (await _host.GetBookingHistoryAsync(booking.Id)).Select(entry => entry.ActionType));
        Assert.Equal(
            [NotificationType.BookingExtensionOffered],
            _host.PushesTo(waiting.Id).Select(push => push.Message.Type));
    }

    /// <summary>
    /// Готовит очередь при единственном свободном месте: в начале теста <paramref name="holderId"/> скрыто закрепляет
    /// его, <paramref name="staleId"/> встаёт в очередь первым, через 30 минут <paramref name="liveId"/> — вторым.
    /// Держатель продлевает бронь в срок первого часа, а время переводится на конец окна ответа: срок первой в очереди
    /// брони прошёл, задание срока не выполнено, вторая бронь жива. Возвращает бронь держателя и просроченную бронь.
    /// </summary>
    private async Task<(Coordination.Bookings.BookingView Held, Coordination.Bookings.BookingView Stale)>
        HolderAndOverdueQueueAsync(Guid holderId, Guid staleId, Guid liveId)
    {
        var held = await _host.CreateAcceptedBookingAsync(holderId);
        Assert.False(held.IsVirtual);
        var staleBooking = await _host.CreateAcceptedBookingAsync(staleId);
        Assert.True(staleBooking.IsVirtual);
        _host.SetTime(Start.AddMinutes(30));
        Assert.True((await _host.CreateAcceptedBookingAsync(liveId)).IsVirtual);
        _host.SetTime(FirstDeadline);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.ExtendBookingAsync(holderId, held.Id)).Outcome);
        _host.SetTime(ReplyWindowEnd);
        return (held, staleBooking);
    }

    /// <summary>
    /// Бронь истекла по сроку, применённому до перераспределения: BookingExpired без инициатора последней записью, без
    /// отмены, одно уведомление об окончании без причины «Мест нет»; задание срока потом ничего не делает.
    /// </summary>
    private async Task AssertExpiredWithoutDeadlineJobAsync(Guid userId, Guid bookingId)
    {
        Assert.Null(await _host.GetCurrentBookingAsync(userId));
        var history = await _host.GetBookingHistoryAsync(bookingId);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExpired],
            history.Select(entry => entry.ActionType));
        Assert.Null(history[^1].InitiatorUserId);
        var notification = await _host.SingleNotificationOfAsync(userId);
        Assert.Equal(NotificationType.BookingEnded, notification.Type);
        Assert.NotEqual("Мест нет", notification.Reason);
        Assert.Single(_host.PushesTo(userId));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }
}
