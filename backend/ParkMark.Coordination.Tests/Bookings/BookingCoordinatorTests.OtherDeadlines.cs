using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Bookings;

/// <summary>
/// «Я приехал» и создание брони, пока «Запуск по времени» отстал (риск Р13): перед решением применяются наступившие
/// сроки чужих броней, а освободившиеся места сначала получает очередь — исход тот же, что при вовремя выполненном
/// задании срока.
/// </summary>
public sealed partial class BookingCoordinatorTests
{
    /// <summary>
    /// Проверяет, что «Я приехал» из очереди получает место, которое скрыто держала бронь с прошедшим сроком, а не
    /// отмену «Мест нет»: та бронь истекает.
    /// </summary>
    [Fact]
    public async Task ArrivingGetsSpotHeldByBookingPastDeadline()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var expiring = await _host.RegisterAsync("EMP002");
        var arriving = await _host.RegisterAsync("EMP003");
        var occupiedSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupiedSpotId);
        var heldSpotId = await _host.AddSpotAsync();
        var expiringBooking = await _host.CreateAcceptedBookingAsync(expiring.Id);
        _host.SetTime(Start.AddMinutes(30));
        var queued = await _host.CreateAcceptedBookingAsync(arriving.Id);
        Assert.True(queued.IsVirtual);
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.ArriveAsync(arriving.Id, queued.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(heldSpotId, result.Data!.Spot.SpotId);
        Assert.Null(await _host.GetCurrentBookingAsync(expiring.Id));
        Assert.Equal(
            HistoryActionType.BookingExpired,
            (await _host.GetBookingHistoryAsync(expiringBooking.Id))[^1].ActionType);
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>
    /// Проверяет, что новая бронь получает скрытое закрепление места, которое держала бронь с прошедшим сроком, а не
    /// уходит в виртуальную очередь: та бронь истекает.
    /// </summary>
    [Fact]
    public async Task CreatingGetsSpotHeldByBookingPastDeadline()
    {
        var expiring = await _host.RegisterAsync("EMP001");
        var user = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        var expiringBooking = await _host.CreateAcceptedBookingAsync(expiring.Id);
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.CreateBookingAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.False(result.Data!.IsVirtual);
        Assert.Null(await _host.GetCurrentBookingAsync(expiring.Id));
        Assert.Equal(
            HistoryActionType.BookingExpired,
            (await _host.GetBookingHistoryAsync(expiringBooking.Id))[^1].ActionType);
    }

    /// <summary>
    /// Проверяет, что место, освобождённое истечением перед созданием брони, сначала получает бронь виртуальной
    /// очереди, как при вовремя выполненном задании срока, а новая бронь встаёт в очередь.
    /// </summary>
    [Fact]
    public async Task CreatingLeavesSpotFreedByExpiryToVirtualQueue()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var expiring = await _host.RegisterAsync("EMP002");
        var queued = await _host.RegisterAsync("EMP003");
        var user = await _host.RegisterAsync("EMP004");
        var occupiedSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupiedSpotId);
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(expiring.Id);
        _host.SetTime(Start.AddMinutes(30));
        Assert.True((await _host.CreateAcceptedBookingAsync(queued.Id)).IsVirtual);
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.CreateBookingAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.True(result.Data!.IsVirtual);
        Assert.False((await _host.GetCurrentBookingAsync(queued.Id))!.IsVirtual);
        Assert.Null(await _host.GetCurrentBookingAsync(expiring.Id));
    }

    /// <summary>
    /// Проверяет, что собственная бронь сотрудника с прошедшим сроком не мешает новой: она истекает, и новая бронь
    /// принимается, а не получает отказ <c>booking_already_active</c>.
    /// </summary>
    [Fact]
    public async Task CreatingAfterOwnBookingPastDeadlineAcceptsNewBooking()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var previous = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.CreateBookingAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.NotEqual(previous.Id, result.Data!.Id);
        Assert.Equal(
            HistoryActionType.BookingExpired,
            (await _host.GetBookingHistoryAsync(previous.Id))[^1].ActionType);
    }
}
