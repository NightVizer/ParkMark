using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Проверяет «Занял» и «Освободить» <see cref="IOccupancyCoordinator"/>: исход и коды отказа, запись истории,
/// повтор по идентификатору клиентского события и сигнал «карта изменилась». Последствия для броней — в части
/// Bookings.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed partial class OccupancyCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>
    /// Проверяет, что «Занял» на свободном месте занимает его сотрудником: ответ — результат, место после действия и
    /// время сервера, а на карте место моё.
    /// </summary>
    [Fact]
    public async Task OccupyingFreeSpotOccupiesItForEmployee()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();

        var result = await _host.OccupyAsync(user.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SyncResult.Accepted, result.Data!.Result);
        Assert.Null(result.Data.ReasonCode);
        Assert.Equal(spotId, result.Data.Spot.SpotId);
        Assert.Equal("1-1", result.Data.Spot.Number);
        Assert.Equal("1", result.Data.Spot.FloorNumber);
        Assert.Equal(SpotStatus.Occupied, result.Data.Spot.Status);
        Assert.Equal(CoordinationTestHost.StartTime, result.Data.ServerTime);
        var spot = await _host.GetSpotAsync(user.Id, spotId);
        Assert.Equal(SpotStatus.Occupied, spot.Status);
        Assert.True(spot.IsMine);
    }

    /// <summary>
    /// Проверяет запись истории «Занял»: SpotOccupied с парковкой, статусами до и после и ссылкой на сохранённую
    /// онлайн-отметку с принятым результатом.
    /// </summary>
    [Fact]
    public async Task OccupyingRecordsSpotOccupiedHistoryLinkedToOccupancyEvent()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var clientEventId = Guid.NewGuid();

        await _host.OccupyAsync(user.Id, spotId, clientEventId);

        var entry = Assert.Single(await _host.GetHistoryByInitiatorAsync(user.Id));
        Assert.Equal(HistoryActionType.SpotOccupied, entry.ActionType);
        Assert.Equal(HistoryStatus.Succeeded, entry.Status);
        Assert.Equal(_host.ParkingId, entry.ParkingId);
        Assert.Equal(CoordinationTestHost.StartTime, entry.CreatedAt);
        var details = Assert.IsType<OccupancyEventHistoryDetails>(entry.OccupancyDetails);
        Assert.Equal(spotId, details.SpotId);
        Assert.Equal(SpotStatus.Free, details.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Occupied, details.NewSpotStatus);
        var occupancyEvent = await _host.FindOccupancyEventAsync(clientEventId);
        Assert.NotNull(occupancyEvent);
        Assert.Equal(occupancyEvent.Id, details.OccupancyEventId);
        Assert.Equal(OccupancyStatus.Occupy, occupancyEvent.Status);
        Assert.Equal(OccupancySource.Online, occupancyEvent.Source);
        Assert.Equal(SyncResult.Accepted, occupancyEvent.SyncResult);
        Assert.Null(occupancyEvent.ReasonCode);
        Assert.Equal(TestParkingActions.DeviceTime, occupancyEvent.DeviceCreatedAt);
    }

    /// <summary>Проверяет, что «Занял» на чужом занятом месте и на месте «под вопросом» отклоняется как занятое.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OccupyingTakenSpotIsRefusedAsNotFree(bool questioned)
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync(spot =>
        {
            spot.Occupy(other.Id, CoordinationTestHost.StartTime.AddHours(-1), []);
            if (questioned)
                spot.MarkQuestioned(CoordinationTestHost.StartTime.AddMinutes(-30));
        });

        var result = await _host.OccupyAsync(user.Id, spotId);

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.SpotNotFree, result.Error?.Code);
    }

    /// <summary>Проверяет, что «Занял» на закрытом месте отклоняется как недоступное.</summary>
    [Fact]
    public async Task OccupyingClosedSpotIsRefusedAsUnavailable()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync(spot => spot.SetActive(false));

        var result = await _host.OccupyAsync(user.Id, spotId);

        Assert.Equal(CoordinationErrorCodes.SpotUnavailable, result.Error?.Code);
    }

    /// <summary>Проверяет, что место для людей с инвалидностью без метки инвалидности занять нельзя, а с меткой — можно.</summary>
    [Fact]
    public async Task OccupyingDisabilitySpotRequiresDisabilityTag()
    {
        var spot = new ParkingSpot("A1", [SpotTag.Invalid]);
        await using var host = await CoordinationTestHost.StartAsync(database, initialSpots: [spot]);
        var user = await host.RegisterAsync("EMP001");
        var disabled = await host.RegisterAsync("EMP002");
        await host.CallAsync<IAccountCoordinator, ScenarioResult>(accounts =>
            accounts.ChangeOwnTagAsync(disabled.Id, UserTag.Disability, enable: true, CancellationToken.None));

        var refused = await host.OccupyAsync(user.Id, spot.Id);
        var accepted = await host.OccupyAsync(disabled.Id, spot.Id);

        Assert.Equal(CoordinationErrorCodes.SpotNotAllowed, refused.Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, accepted.Outcome);
    }

    /// <summary>Проверяет, что сотрудник, уже занимающий место, второе занять не может.</summary>
    [Fact]
    public async Task OccupyingSecondSpotIsRefusedAsAlreadyOccupying()
    {
        var user = await _host.RegisterAsync("EMP001");
        var first = await _host.AddSpotAsync();
        var second = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, first);

        var result = await _host.OccupyAsync(user.Id, second);

        Assert.Equal(CoordinationErrorCodes.AlreadyOccupying, result.Error?.Code);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, second)).Status);
    }

    /// <summary>Проверяет, что «Занял» и «Освободить» на неизвестном месте отклоняются как «места нет».</summary>
    [Fact]
    public async Task ActionOnUnknownSpotIsRefusedAsSpotNotFound()
    {
        var user = await _host.RegisterAsync("EMP001");

        var occupy = await _host.OccupyAsync(user.Id, Guid.NewGuid());
        var release = await _host.ReleaseAsync(user.Id, Guid.NewGuid());

        Assert.Equal(CoordinationErrorCodes.SpotNotFound, occupy.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.SpotNotFound, release.Error?.Code);
    }

    /// <summary>Проверяет, что отметка пользователя, которого больше нет, отклоняется как неаутентифицированная.</summary>
    [Fact]
    public async Task ActionOfMissingUserIsRefusedAsUnauthenticated()
    {
        var spotId = await _host.AddSpotAsync();

        var result = await _host.OccupyAsync(Guid.NewGuid(), spotId);

        Assert.Equal(CoordinationErrorCodes.Unauthenticated, result.Error?.Code);
    }

    /// <summary>Проверяет, что отметка без идентификатора клиентского события не проходит проверку.</summary>
    [Fact]
    public async Task ActionWithoutClientEventIdIsRefusedAsValidationFailed()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();

        var result = await _host.OccupyAsync(user.Id, spotId, Guid.Empty);

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, result.Error?.Code);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, spotId)).Status);
    }

    /// <summary>Проверяет, что отказ «Занял» ничего не сохраняет: ни отметки, ни истории, ни сигнала карты.</summary>
    [Fact]
    public async Task RefusedOccupySavesNothingAndSendsNoMapSignal()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync(spot => spot.SetActive(false));
        var clientEventId = Guid.NewGuid();

        await _host.OccupyAsync(user.Id, spotId, clientEventId);

        Assert.Null(await _host.FindOccupancyEventAsync(clientEventId));
        Assert.Empty(await _host.GetHistoryByInitiatorAsync(user.Id));
        Assert.Empty(_host.MapUpdates.Updates);
    }

    /// <summary>Проверяет, что «Освободить» своё место освобождает его и пишет в историю SpotReleased.</summary>
    [Fact]
    public async Task ReleasingOwnSpotFreesItAndRecordsSpotReleased()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        _host.Time.Advance(TimeSpan.FromHours(2));

        var result = await _host.ReleaseAsync(user.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SyncResult.Accepted, result.Data!.Result);
        Assert.Equal(SpotStatus.Free, result.Data.Spot.Status);
        Assert.Equal(CoordinationTestHost.StartTime.AddHours(2), result.Data.ServerTime);
        var spot = await _host.GetSpotAsync(user.Id, spotId);
        Assert.Equal(SpotStatus.Free, spot.Status);
        Assert.False(spot.IsMine);
        var released = (await _host.GetHistoryByInitiatorAsync(user.Id))[0];
        Assert.Equal(HistoryActionType.SpotReleased, released.ActionType);
        Assert.Equal(_host.ParkingId, released.ParkingId);
        Assert.Equal(SpotStatus.Occupied, released.OccupancyDetails!.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Free, released.OccupancyDetails.NewSpotStatus);
    }

    /// <summary>Проверяет, что своё место «под вопросом» тоже можно освободить.</summary>
    [Fact]
    public async Task ReleasingOwnQuestionedSpotFreesIt()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync(spot =>
        {
            spot.Occupy(user.Id, CoordinationTestHost.StartTime.AddHours(-10), []);
            spot.MarkQuestioned(CoordinationTestHost.StartTime.AddHours(-6));
        });

        var result = await _host.ReleaseAsync(user.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, spotId)).Status);
    }

    /// <summary>Проверяет, что освободить чужое или незанятое место нельзя.</summary>
    [Fact]
    public async Task ReleasingSomeoneElsesOrFreeSpotIsRefusedAsNotYourSpot()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var othersSpot = await _host.AddSpotAsync(spot => spot.Occupy(other.Id, CoordinationTestHost.StartTime, []));
        var freeSpot = await _host.AddSpotAsync();

        var foreign = await _host.ReleaseAsync(user.Id, othersSpot);
        var free = await _host.ReleaseAsync(user.Id, freeSpot);

        Assert.Equal(CoordinationErrorCodes.NotYourSpot, foreign.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.NotYourSpot, free.Error?.Code);
        Assert.Equal(SpotStatus.Occupied, (await _host.GetSpotAsync(other.Id, othersSpot)).Status);
    }

    /// <summary>
    /// Проверяет, что повтор «Занял» с тем же идентификатором клиентского события возвращает первый результат и
    /// ничего не применяет снова: место, освобождённое после первой отметки, остаётся свободным.
    /// </summary>
    [Fact]
    public async Task RepeatedOccupyReturnsFirstResultAndAppliesNothing()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var clientEventId = Guid.NewGuid();
        await _host.OccupyAsync(user.Id, spotId, clientEventId);
        await _host.ReleaseAsync(user.Id, spotId);
        var signalsBefore = _host.MapUpdates.Updates.Count;

        var repeated = await _host.OccupyAsync(user.Id, spotId, clientEventId);

        Assert.Equal(ScenarioOutcome.Succeeded, repeated.Outcome);
        Assert.Equal(SyncResult.Accepted, repeated.Data!.Result);
        Assert.Equal(SpotStatus.Free, repeated.Data.Spot.Status);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, spotId)).Status);
        Assert.Equal(2, (await _host.GetHistoryByInitiatorAsync(user.Id)).Count);
        Assert.Equal(signalsBefore, _host.MapUpdates.Updates.Count);
    }

    /// <summary>
    /// Проверяет, что повтор возвращает сохранённый первый результат вместе с кодом причины, например отказ
    /// офлайн-отметки, и место не меняет.
    /// </summary>
    [Fact]
    public async Task RepeatReturnsStoredFirstResultWithReasonCode()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var clientEventId = Guid.NewGuid();
        await _host.SeedAsync(services =>
        {
            var stored = new OccupancyEvent(user.Id, spotId, OccupancyStatus.Occupy, OccupancySource.Offline,
                clientEventId, TestParkingActions.DeviceTime, CoordinationTestHost.StartTime);
            stored.RecordFirstResult(SyncResult.Rejected, CoordinationTestHost.StartTime, CoordinationErrorCodes.Forbidden);
            return services.GetRequiredService<IOccupancyEventRepository>().AddAsync(stored);
        });

        var repeated = await _host.OccupyAsync(user.Id, spotId, clientEventId);

        Assert.Equal(ScenarioOutcome.Succeeded, repeated.Outcome);
        Assert.Equal(SyncResult.Rejected, repeated.Data!.Result);
        Assert.Equal(CoordinationErrorCodes.Forbidden, repeated.Data.ReasonCode);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, spotId)).Status);
    }

    /// <summary>
    /// Проверяет, что идентификатор клиентского события чужой отметки — другого пользователя, места или действия —
    /// даёт <c>validation_failed</c>, а не чужой результат.
    /// </summary>
    [Fact]
    public async Task ClientEventIdOfAnotherActionIsRefusedAsValidationFailed()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        var otherSpotId = await _host.AddSpotAsync();
        var clientEventId = Guid.NewGuid();
        await _host.OccupyAsync(user.Id, spotId, clientEventId);

        var otherUser = await _host.OccupyAsync(other.Id, spotId, clientEventId);
        var otherSpot = await _host.OccupyAsync(user.Id, otherSpotId, clientEventId);
        var otherAction = await _host.ReleaseAsync(user.Id, spotId, clientEventId);

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, otherUser.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, otherSpot.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, otherAction.Error?.Code);
        Assert.Equal(SpotStatus.Occupied, (await _host.GetSpotAsync(user.Id, spotId)).Status);
    }

    /// <summary>
    /// Проверяет, что сигнал «карта изменилась» уходит один раз на сценарий, со списком изменённых мест, и уже после
    /// фиксации: в момент сигнала карта показывает место занятым.
    /// </summary>
    [Fact]
    public async Task MapSignalIsSentOncePerScenarioAfterCommit()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        SpotStatus? statusSeenBySignal = null;
        _host.MapUpdates.OnPublish = async () =>
            statusSeenBySignal = (await _host.GetSpotAsync(user.Id, spotId)).Status;

        await _host.OccupyAsync(user.Id, spotId);

        var update = Assert.Single(_host.MapUpdates.Updates);
        Assert.Equal(_host.ParkingId, update.ParkingId);
        Assert.Equal(new[] { spotId }, update.SpotIds);
        Assert.Equal(SpotStatus.Occupied, statusSeenBySignal);
    }

    /// <summary>Проверяет, что сломанный сигнал карты не отменяет «Занял»: сбой журналируется, исход не меняется.</summary>
    [Fact]
    public async Task FailingMapSignalDoesNotUndoOccupy()
    {
        const string failure = "Канал карты недоступен.";
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        _host.MapUpdates.FailWith = failure;

        var result = await _host.OccupyAsync(user.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Occupied, (await _host.GetSpotAsync(user.Id, spotId)).Status);
        var logged = Assert.Single(_host.Log.Entries, e =>
            Equals(e.Properties.GetValueOrDefault("EventCode"), "scenario.after-commit-failed"));
        Assert.Equal(LogLevel.Error, logged.Level);
        Assert.Equal("occupancy.occupy", logged.Properties["Operation"]);
    }

    /// <summary>
    /// Проверяет, что из двух одновременных «Занял» на одно место его получает ровно один сотрудник, и оба сценария
    /// завершаются с первой попытки: их выстраивает блокировка парковки, а не отклонённая фиксация и повтор.
    /// </summary>
    [Fact]
    public async Task OfTwoConcurrentOccupiesOfOneSpotExactlyOneSucceeds()
    {
        var first = await _host.RegisterAsync("EMP001");
        var second = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();

        var results = await Task.WhenAll(
            Task.Run(() => _host.OccupyAsync(first.Id, spotId)),
            Task.Run(() => _host.OccupyAsync(second.Id, spotId)));

        Assert.Single(results, r => r.Outcome == ScenarioOutcome.Succeeded);
        Assert.Single(results, r => r.Error?.Code == CoordinationErrorCodes.SpotNotFree);
        var occupyAttempts = _host.Log.Entries
            .Where(e => Equals(e.Properties.GetValueOrDefault("EventCode"), "scenario.finished")
                && Equals(e.Properties.GetValueOrDefault("Operation"), "occupancy.occupy"))
            .Select(e => e.Properties["Attempt"]);
        Assert.Equal(new object?[] { 1, 1 }, occupyAttempts);
        var winner = results[0].Outcome == ScenarioOutcome.Succeeded ? first : second;
        Assert.True((await _host.GetSpotAsync(winner.Id, spotId)).IsMine);
    }

    /// <summary>
    /// Проверяет, что у сценария одно время: часы сдвигаются при каждом чтении, а время занятия в ответе, на карте
    /// администратора и в истории совпадает.
    /// </summary>
    [Fact]
    public async Task ScenarioUsesOneTimeForResponseMapAndHistory()
    {
        var user = await _host.RegisterAsync("EMP001");
        var admin = await _host.RegisterAsync("ADM001");
        var spotId = await _host.AddSpotAsync();
        _host.Time.AutoAdvanceAmount = TimeSpan.FromSeconds(1);

        var result = await _host.OccupyAsync(user.Id, spotId);

        var occupiedAt = result.Data!.ServerTime;
        Assert.Equal(occupiedAt, (await _host.GetSpotAsync(admin.Id, spotId)).Occupant?.OccupiedAt);
        Assert.Equal(occupiedAt, Assert.Single(await _host.GetHistoryByInitiatorAsync(user.Id)).CreatedAt);
    }
}
