using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;
using static ParkMark.Coordination.Tests.Infrastructure.TestNightActions;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Очередь сразу после полуночи, пока «Запуск по времени» ещё не обработал вчерашние сроки (риски Р3, Р7): вчерашние
/// брони не получают мест нового дня — полночь для них наступивший срок, и перед перераспределением они истекают.
/// </summary>
public sealed partial class OccupancyCoordinatorTests
{
    /// <summary>
    /// Проверяет, что место, освобождённое сразу после полуночи, получает сегодняшняя бронь из очереди, а не вчерашняя,
    /// хотя вчерашняя создана раньше и её срок ещё не обработан заданием: вчерашняя бронь истекает (Р7).
    /// </summary>
    [Fact]
    public async Task SpotReleasedAfterMidnightGoesToTodaysQueueNotYesterdays()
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
        Assert.True((await _host.CreateAcceptedBookingAsync(today.Id)).IsVirtual);

        await _host.ReleaseAsync(occupant.Id, spotId);

        Assert.False((await _host.GetCurrentBookingAsync(today.Id))!.IsVirtual);
        // Полночь — наступивший срок вчерашней брони: он применяется до перераспределения (Р7), бронь истекает.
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
    /// свободном месте сегодняшняя бронь получает его, когда владелец вчерашней брони её отменяет (после полуночи это
    /// истечение).
    /// </summary>
    [Fact]
    public async Task CancellingYesterdaysHeldBookingAfterMidnightGivesSpotToToday()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var today = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        _host.SetTime(FirstMidnight.AddMinutes(-30));
        var held = await _host.CreateAcceptedBookingAsync(holder.Id);
        _host.SetTime(FirstMidnight.AddMinutes(5));
        Assert.True((await _host.CreateAcceptedBookingAsync(today.Id)).IsVirtual);

        await _host.CancelBookingAsync(holder.Id, held.Id);

        Assert.False((await _host.GetCurrentBookingAsync(today.Id))!.IsVirtual);
    }
}
