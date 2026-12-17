using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;
using static ParkMark.Coordination.Tests.Infrastructure.TestNightActions;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Сразу после полуночи, пока «Запуск по времени» ещё не обработал вчерашние сроки (риски Р3, Р7, Р13): полночь для
/// вчерашних броней — наступивший срок, поэтому перед созданием брони и перед перераспределением они истекают и мест
/// нового дня не получают.
/// </summary>
public sealed partial class OccupancyCoordinatorTests
{
    /// <summary>
    /// Проверяет, что бронь, созданная сразу после полуночи, получает место вчерашней брони, а вчерашние брони — и
    /// скрыто закрепившая место, и стоявшая в очереди раньше сегодняшней — истекают, хотя задание срока ещё не
    /// выполнено.
    /// </summary>
    [Fact]
    public async Task BookingAfterMidnightTakesSpotOfYesterdaysBookings()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var holder = await _host.RegisterAsync("EMP002");
        var yesterday = await _host.RegisterAsync("EMP003");
        var today = await _host.RegisterAsync("EMP004");
        var spotId = await _host.AddSpotAsync();
        await _host.AddSpotAsync();
        _host.SetTime(FirstMidnight.AddHours(-2));
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.CreateAcceptedBookingAsync(holder.Id);
        Assert.True((await _host.CreateAcceptedBookingAsync(yesterday.Id)).IsVirtual);
        _host.SetTime(FirstMidnight.AddMinutes(5));

        var booking = await _host.CreateAcceptedBookingAsync(today.Id);

        Assert.False(booking.IsVirtual);
        Assert.Null(await _host.GetCurrentBookingAsync(holder.Id));
        Assert.Null(await _host.GetCurrentBookingAsync(yesterday.Id));
    }

    /// <summary>
    /// Проверяет, что «Занял» сразу после полуночи на месте, скрыто закреплённом за вчерашней бронью, проходит: место
    /// занято, а вчерашняя бронь истекает в том же сценарии, и заданию срока потом делать нечего.
    /// </summary>
    [Fact]
    public async Task OccupyingSpotHeldByYesterdaysBookingAfterMidnightSucceeds()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        _host.SetTime(FirstMidnight.AddMinutes(-30));
        await _host.CreateAcceptedBookingAsync(holder.Id);
        _host.SetTime(FirstMidnight.AddMinutes(5));

        var result = await _host.OccupyAsync(occupant.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        Assert.Null(await _host.GetCurrentBookingAsync(holder.Id));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>
    /// Проверяет, что вчерашняя бронь, задание срока которой ещё не выполнено, не мешает сегодняшней: при единственном
    /// месте сегодняшняя бронь получает его сразу, а отмена вчерашней брони потом ничего не меняет — она уже истекла.
    /// </summary>
    [Fact]
    public async Task BookingAfterMidnightTakesOnlySpotHeldByYesterdaysBooking()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var today = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        _host.SetTime(FirstMidnight.AddMinutes(-30));
        var held = await _host.CreateAcceptedBookingAsync(holder.Id);
        _host.SetTime(FirstMidnight.AddMinutes(5));

        var booking = await _host.CreateAcceptedBookingAsync(today.Id);
        var cancel = await _host.CancelBookingAsync(holder.Id, held.Id);

        Assert.False(booking.IsVirtual);
        Assert.Equal(ScenarioOutcome.Succeeded, cancel.Outcome);
        Assert.False((await _host.GetCurrentBookingAsync(today.Id))!.IsVirtual);
        Assert.Equal(
            HistoryActionType.BookingExpired,
            (await _host.GetBookingHistoryAsync(held.Id))[^1].ActionType);
    }
}
