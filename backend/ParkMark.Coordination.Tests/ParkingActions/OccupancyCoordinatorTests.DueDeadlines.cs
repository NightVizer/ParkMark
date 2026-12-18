using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Перераспределение, пока «Запуск по времени» отстал (риск Р7): наступившие сроки ожидающих броней применяются до
/// перераспределения тем же путём, что задание срока. Бронь с прошедшим сроком истекает, а не получает место или отмену
/// «Мест нет»; задание срока, пришедшее позже, ничего не меняет.
/// </summary>
public sealed partial class OccupancyCoordinatorTests
{
    /// <summary>
    /// Проверяет, что освобождённое место не уходит первой в очереди брони, срок которой прошёл: она истекает
    /// (история BookingExpired без инициатора, уведомление об окончании), а место получает живая бронь очереди.
    /// </summary>
    [Fact]
    public async Task ReleasedSpotSkipsQueuedBookingPastDeadlineAndExpiresIt()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var holder = await _host.RegisterAsync("EMP002");
        var expiring = await _host.RegisterAsync("EMP003");
        var live = await _host.RegisterAsync("EMP004");
        await _host.AddPushSubscriptionAsync(expiring.Id);
        var occupiedSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupiedSpotId);
        await _host.AddSpotAsync();
        var (_, expiringBooking) = await HolderAndExpiringQueueAsync(holder.Id, expiring.Id, live.Id);

        await _host.ReleaseAsync(occupant.Id, occupiedSpotId);

        Assert.False((await _host.GetCurrentBookingAsync(live.Id))!.IsVirtual);
        await AssertExpiredWithoutDeadlineJobAsync(expiring.Id, expiringBooking.Id);
    }

    /// <summary>
    /// Проверяет то же при отмене брони со скрытым закреплением: снятое закрепление получает живая бронь очереди, а
    /// бронь с прошедшим сроком, стоявшая в очереди раньше, истекает.
    /// </summary>
    [Fact]
    public async Task CancelledHoldSkipsQueuedBookingPastDeadlineAndExpiresIt()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var holder = await _host.RegisterAsync("EMP002");
        var expiring = await _host.RegisterAsync("EMP003");
        var live = await _host.RegisterAsync("EMP004");
        await _host.AddPushSubscriptionAsync(expiring.Id);
        var occupiedSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupiedSpotId);
        await _host.AddSpotAsync();
        var (held, expiringBooking) = await HolderAndExpiringQueueAsync(holder.Id, expiring.Id, live.Id);

        await _host.CancelBookingAsync(holder.Id, held.Id);

        Assert.False((await _host.GetCurrentBookingAsync(live.Id))!.IsVirtual);
        await AssertExpiredWithoutDeadlineJobAsync(expiring.Id, expiringBooking.Id);
    }

    /// <summary>
    /// Проверяет, что «Занял», после которого у владельца брони с прошедшим сроком вместимость стала 0, даёт истечение брони,
    /// а не отмену «Мест нет».
    /// </summary>
    [Fact]
    public async Task OccupyingLastSpotExpiresBookingPastDeadlineInsteadOfNoSpots()
    {
        var expiring = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        await _host.AddPushSubscriptionAsync(expiring.Id);
        var spotId = await _host.AddSpotAsync();
        var expiringBooking = await _host.CreateAcceptedBookingAsync(expiring.Id);
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.OccupyAsync(occupant.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        await AssertExpiredWithoutDeadlineJobAsync(expiring.Id, expiringBooking.Id);
    }

    /// <summary>
    /// Проверяет, что «Занял» на месте, скрыто закреплённом за бронью с прошедшим сроком, даёт её истечение, а не перенос
    /// закрепления на другое место.
    /// </summary>
    [Fact]
    public async Task OccupyingSpotHeldByBookingPastDeadlineExpiresIt()
    {
        var expiring = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        await _host.AddPushSubscriptionAsync(expiring.Id);
        var heldSpotId = await _host.AddSpotAsync();
        var expiringBooking = await _host.CreateAcceptedBookingAsync(expiring.Id);
        await _host.AddSpotAsync();
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.OccupyAsync(occupant.Id, heldSpotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        await AssertExpiredWithoutDeadlineJobAsync(expiring.Id, expiringBooking.Id);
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
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(
            [NotificationType.BookingExtensionOffered],
            _host.PushesTo(waiting.Id).Select(push => push.Message.Type));
    }

    /// <summary>
    /// Проверяет, что бронь, получившая наступившее предложение продления перед перераспределением, в том же сценарии
    /// может быть отменена «Мест нет»: «Я приехал» по единственному месту проходит, а бронь очереди, у владельца
    /// которой вместимость стала 0, получает в истории сначала предложение, затем отмену — новое задание срока ещё не
    /// зафиксировано, но сценарий его находит. Уведомление одно — об окончании брони: предложение для брони, которая
    /// к концу сценария уже не ждёт ответа, не уходит.
    /// </summary>
    [Fact]
    public async Task ArrivalCancelsQueuedBookingWithNoSpotsAfterApplyingItsDueOffer()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var queued = await _host.RegisterAsync("EMP002");
        await _host.AddPushSubscriptionAsync(queued.Id);
        await _host.AddSpotAsync();
        var held = await _host.CreateAcceptedBookingAsync(holder.Id);
        var booking = await _host.CreateAcceptedBookingAsync(queued.Id);
        Assert.True(booking.IsVirtual);
        _host.SetTime(FirstDeadline.AddMinutes(3));

        var arrival = await _host.ArriveAsync(holder.Id, held.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, arrival.Outcome);
        Assert.Null(await _host.GetCurrentBookingAsync(queued.Id));
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExtensionOffered, HistoryActionType.BookingCancelled],
            (await _host.GetBookingHistoryAsync(booking.Id)).Select(entry => entry.ActionType));
        Assert.Equal(NotificationType.BookingEnded, (await _host.SingleNotificationOfAsync(queued.Id)).Type);
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(
            [NotificationType.BookingEnded],
            _host.PushesTo(queued.Id).Select(push => push.Message.Type));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>
    /// Проверяет, что ожидающая бронь без задания срока (испорченные данные) не роняет чужой сценарий: «Освободить»
    /// проходит, а наступившие сроки этой брони просто не применяются.
    /// </summary>
    [Fact]
    public async Task BookingWithoutDeadlineJobDoesNotBreakRelease()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var broken = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.AddSpotAsync();
        await _host.SeedAsync(services => services.GetRequiredService<IBookingRepository>()
            .AddAsync(new Booking(broken.Id, _host.ParkingId, Start)));
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.ReleaseAsync(occupant.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(occupant.Id, spotId)).Status);
    }

    /// <summary>
    /// Готовит очередь при единственном свободном месте: в начале теста <paramref name="holderId"/> скрыто закрепляет
    /// его, <paramref name="expiringId"/> встаёт в очередь первым, через 30 минут <paramref name="liveId"/> — вторым.
    /// Держатель продлевает бронь в срок первого часа, а время переводится на конец окна ответа: срок первой в очереди
    /// брони прошёл, задание срока не выполнено, вторая бронь жива. Возвращает бронь держателя и бронь с прошедшим сроком.
    /// </summary>
    private async Task<(Coordination.Bookings.BookingView Held, Coordination.Bookings.BookingView Stale)>
        HolderAndExpiringQueueAsync(Guid holderId, Guid expiringId, Guid liveId)
    {
        var held = await _host.CreateAcceptedBookingAsync(holderId);
        Assert.False(held.IsVirtual);
        var expiringBooking = await _host.CreateAcceptedBookingAsync(expiringId);
        Assert.True(expiringBooking.IsVirtual);
        _host.SetTime(Start.AddMinutes(30));
        Assert.True((await _host.CreateAcceptedBookingAsync(liveId)).IsVirtual);
        _host.SetTime(FirstDeadline);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.ExtendBookingAsync(holderId, held.Id)).Outcome);
        _host.SetTime(ReplyWindowEnd);
        return (held, expiringBooking);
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
        await _host.ProcessDueRetriesAsync();
        Assert.Single(_host.PushesTo(userId));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }
}
