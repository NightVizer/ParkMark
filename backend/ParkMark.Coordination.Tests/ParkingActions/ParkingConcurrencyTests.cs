using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Проверяет защиту от гонок в доступе к БД (ADR-0002): блокировку парковки и страховочный токен конкурентности xmin
/// у места. Гонка двух «Занял» их не различает, поэтому тест работает двумя транзакциями через публичные репозитории
/// (решение пользователя 14.12.2026).
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ParkingConcurrencyTests(PostgresDatabase database) : IAsyncLifetime
{
    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>Проверяет, что вторая блокировка парковки ждёт, пока первая транзакция не зафиксируется.</summary>
    [Fact]
    public async Task SecondParkingLockWaitsForFirstTransaction()
    {
        await using var first = _host.CreateScope();
        await using var second = _host.CreateScope();
        var firstWork = first.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var secondWork = second.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await firstWork.BeginAsync();
        await first.ServiceProvider.GetRequiredService<IParkingRepository>().LockAsync(_host.ParkingId);
        await secondWork.BeginAsync();

        var secondLock = second.ServiceProvider.GetRequiredService<IParkingRepository>().LockAsync(_host.ParkingId);
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        var waitedWhileFirstOpen = !secondLock.IsCompleted;
        await firstWork.CommitAsync();
        await secondLock.WaitAsync(TimeSpan.FromSeconds(10));
        await secondWork.RollbackAsync();

        Assert.True(waitedWhileFirstOpen);
    }

    /// <summary>
    /// Проверяет страховку: если две транзакции без блокировки изменили одно и то же место, вторая фиксация отклонена
    /// (<see cref="CommitResult.Failed"/>), а не перезаписывает первую.
    /// </summary>
    [Fact]
    public async Task ConcurrentSpotChangeWithoutLockIsRejectedOnSecondCommit()
    {
        var firstUser = await _host.RegisterAsync("EMP001");
        var secondUser = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await using var first = _host.CreateScope();
        await using var second = _host.CreateScope();
        var firstWork = first.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var secondWork = second.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await firstWork.BeginAsync();
        await secondWork.BeginAsync();
        var firstSpot = await first.ServiceProvider.GetRequiredService<IParkingRepository>().GetParkingSpotByIdAsync(spotId);
        var secondSpot = await second.ServiceProvider.GetRequiredService<IParkingRepository>().GetParkingSpotByIdAsync(spotId);
        firstSpot!.Occupy(firstUser.Id, CoordinationTestHost.StartTime, []);
        secondSpot!.Occupy(secondUser.Id, CoordinationTestHost.StartTime, []);

        var firstCommit = await firstWork.CommitAsync();
        var secondCommit = await secondWork.CommitAsync();

        Assert.Equal(CommitResult.Succeeded, firstCommit);
        Assert.Equal(CommitResult.Failed, secondCommit);
        Assert.True((await _host.GetSpotAsync(firstUser.Id, spotId)).IsMine);
    }
}
