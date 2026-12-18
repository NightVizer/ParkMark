using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Bookings;

/// <summary>
/// Проверяет гонки броней: одновременные сценарии в разных областях DI выстраивает блокировка парковки (ADR-0002),
/// страховка — токен конкурентности xmin у брони.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class BookingConcurrencyTests(PostgresDatabase database) : IAsyncLifetime
{
    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>Проверяет, что две одновременные попытки одного сотрудника дают одну бронь, вторая — <c>booking_already_active</c>.</summary>
    [Fact]
    public async Task TwoConcurrentBookingsOfOneEmployeeGiveOneBooking()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();

        var results = await Task.WhenAll(
            Task.Run(() => _host.CreateBookingAsync(user.Id)),
            Task.Run(() => _host.CreateBookingAsync(user.Id)));

        var accepted = Assert.Single(results, r => r.Outcome == ScenarioOutcome.Succeeded);
        Assert.Single(results, r => r.Error?.Code == CoordinationErrorCodes.BookingAlreadyActive);
        Assert.Equal(accepted.Data!.Id, (await _host.GetCurrentBookingAsync(user.Id))?.Id);
    }

    /// <summary>
    /// Проверяет личный лимит N + 5 при одновременных бронях разных сотрудников: при одном месте из восьми
    /// одновременных броней принимаются ровно шесть, остальные получают «Мест нет».
    /// </summary>
    [Fact]
    public async Task ConcurrentBookingsOfDifferentEmployeesKeepPersonalLimit()
    {
        await _host.AddSpotAsync();
        var users = new List<Guid>();
        for (var n = 1; n <= 8; n++)
            users.Add((await _host.RegisterAsync($"EMP{n:000}")).Id);

        var results = await Task.WhenAll(users.Select(id => Task.Run(() => _host.CreateBookingAsync(id))));

        Assert.Equal(6, results.Count(r => r.Outcome == ScenarioOutcome.Succeeded));
        Assert.Equal(2, results.Count(r => r.Error?.Code == CoordinationErrorCodes.NoSpots));
    }

    /// <summary>
    /// Проверяет, что одновременные брони не закрепляют одно место за двумя бронями: при двух местах из четырёх
    /// одновременных броней со скрытым закреплением ровно две, остальные — в виртуальной очереди.
    /// </summary>
    [Fact]
    public async Task ConcurrentBookingsDoNotHoldOneSpotTwice()
    {
        await _host.AddSpotAsync();
        await _host.AddSpotAsync();
        var users = new List<Guid>();
        for (var n = 1; n <= 4; n++)
            users.Add((await _host.RegisterAsync($"EMP{n:000}")).Id);

        var results = await Task.WhenAll(users.Select(id => Task.Run(() => _host.CreateBookingAsync(id))));

        Assert.All(results, r => Assert.Equal(ScenarioOutcome.Succeeded, r.Outcome));
        Assert.Equal(2, results.Count(r => !r.Data!.IsVirtual));
    }

    /// <summary>
    /// Проверяет, что отмена и срок в одну и ту же секунду (конец окна ответа) дают один исход: одну запись об
    /// окончании брони в истории и одно уведомление.
    /// </summary>
    [Fact]
    public async Task CancelAndDeadlineInSameSecondGiveOneOutcome()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(CoordinationTestHost.StartTime.AddHours(1));
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(CoordinationTestHost.StartTime.AddHours(1).AddMinutes(10));

        var cancel = Task.Run(() => _host.CancelBookingAsync(user.Id, booking.Id));
        var deadline = Task.Run(() => _host.ProcessDueDeadlinesAsync());
        await Task.WhenAll(cancel, deadline);

        Assert.Equal(ScenarioOutcome.Succeeded, (await cancel).Outcome);
        Assert.Equal(0, (await deadline).Failed);
        var endings = (await _host.GetBookingHistoryAsync(booking.Id))
            .Where(entry => entry.ActionType is HistoryActionType.BookingCancelled or HistoryActionType.BookingExpired);
        Assert.Single(endings);
        await _host.ProcessDueRetriesAsync();
        Assert.Single(_host.PushesTo(user.Id), push => push.Message.Type == NotificationType.BookingEnded);
    }

    /// <summary>
    /// Проверяет, что одновременные «Я приехал» по брони с закреплением единственного места и «Занял» на это место
    /// не отдают его двоим: успешен ровно один сценарий, и место занимает ровно один сотрудник.
    /// </summary>
    [Fact]
    public async Task ConcurrentArrivalAndOccupyDoNotGiveSpotToBoth()
    {
        var arriving = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(arriving.Id);

        var arrive = Task.Run(() => _host.ArriveAsync(arriving.Id, booking.Id));
        var occupy = Task.Run(() => _host.OccupyAsync(occupant.Id, spotId));
        await Task.WhenAll(arrive, occupy);

        Assert.Single(
            [(await arrive).Outcome, (await occupy).Outcome],
            outcome => outcome == ScenarioOutcome.Succeeded);
        var owners = new[]
        {
            (await _host.GetSpotAsync(arriving.Id, spotId)).IsMine,
            (await _host.GetSpotAsync(occupant.Id, spotId)).IsMine
        };
        Assert.Single(owners, isMine => isMine);
    }

    /// <summary>
    /// Проверяет страховку: если две транзакции без блокировки изменили одну и ту же бронь, вторая фиксация отклонена
    /// (<see cref="CommitResult.Failed"/>), а не перезаписывает первую. Гонка сценариев этого не различает: их
    /// выстраивает блокировка, поэтому тест работает двумя транзакциями через публичные репозитории (как у места).
    /// </summary>
    [Fact]
    public async Task ConcurrentBookingChangeWithoutLockIsRejectedOnSecondCommit()
    {
        var user = await _host.RegisterAsync("EMP001");
        var bookingId = await _host.AddBookingAsync(user.Id);
        await using var first = _host.CreateScope();
        await using var second = _host.CreateScope();
        var firstWork = first.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var secondWork = second.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await firstWork.BeginAsync();
        await secondWork.BeginAsync();
        var firstBooking = await first.ServiceProvider.GetRequiredService<IBookingRepository>().GetByIdAsync(bookingId);
        var secondBooking = await second.ServiceProvider.GetRequiredService<IBookingRepository>().GetByIdAsync(bookingId);
        firstBooking!.Cancel(BookingEndReason.UserRequested, CoordinationTestHost.StartTime);
        secondBooking!.Expire(CoordinationTestHost.StartTime);

        var firstCommit = await firstWork.CommitAsync();
        var secondCommit = await secondWork.CommitAsync();

        Assert.Equal(CommitResult.Succeeded, firstCommit);
        Assert.Equal(CommitResult.Failed, secondCommit);
        await using var check = _host.CreateScope();
        var saved = await check.ServiceProvider.GetRequiredService<IBookingRepository>().GetByIdAsync(bookingId);
        Assert.Equal(BookingStatus.Cancelled, saved!.Status);
    }
}
