using ParkMark.Coordination.Offline;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;
using static ParkMark.Coordination.Tests.Infrastructure.TestOfflineActions;

namespace ParkMark.Coordination.Tests.Offline;

/// <summary>
/// Проверяет приём очереди офлайн-действий <see cref="IOfflineSyncCoordinator"/>: порядок и отдельные транзакции,
/// исходы «принято», «отклонено» и «офлайн-конфликт» с кодами причин, повтор очереди и уведомления администраторам.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class OfflineSyncCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = CoordinationTestHost.StartTime;

    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>
    /// Проверяет, что принятое офлайн-«Занял» применяется как онлайн: исход «принято» без кода причины и время сервера;
    /// место занято сотрудником; в истории SpotOccupied от его имени со ссылкой на сохранённое действие; ушёл сигнал карты.
    /// </summary>
    [Fact]
    public async Task AcceptedOfflineOccupyIsAppliedLikeOnline()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var command = OfflineOccupy(spotId);
        _host.SetTime(Start.AddMinutes(3));

        var result = await _host.SubmitOfflineAsync(user.Id, command);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(Start.AddMinutes(3), result.Data!.ServerTime);
        var outcome = Assert.Single(result.Data.Results);
        Assert.Equal(new OfflineEventResultView(command.ClientEventId, SyncResult.Accepted, null), outcome);
        Assert.True((await _host.GetSpotAsync(user.Id, spotId)).IsMine);
        var stored = await _host.FindOccupancyEventAsync(command.ClientEventId);
        Assert.Equal(OccupancySource.Offline, stored!.Source);
        Assert.Equal(SyncResult.Accepted, stored.SyncResult);
        var entry = Assert.Single(await _host.GetHistoryByInitiatorAsync(user.Id));
        Assert.Equal(HistoryActionType.SpotOccupied, entry.ActionType);
        Assert.Equal(stored.Id, entry.OccupancyDetails!.OccupancyEventId);
        Assert.Equal(spotId, Assert.Single(_host.MapUpdates.Updates).SpotIds.Single());
    }

    /// <summary>
    /// Проверяет, что действия применяются по возрастанию порядкового номера, а не по порядку в запросе: «Освободить»
    /// с номером 2 после «Занял» с номером 1 принято, место свободно; исходы идут в порядке очереди.
    /// </summary>
    [Fact]
    public async Task ActionsAreAppliedInSequenceOrder()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var occupy = OfflineOccupy(spotId, sequence: 1);
        var release = OfflineRelease(spotId, sequence: 2);

        var result = await _host.SubmitOfflineAsync(user.Id, release, occupy);

        Assert.Equal(
            [
                new OfflineEventResultView(occupy.ClientEventId, SyncResult.Accepted, null),
                new OfflineEventResultView(release.ClientEventId, SyncResult.Accepted, null)
            ],
            result.Data!.Results);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, spotId)).Status);
    }

    /// <summary>
    /// Проверяет, что исход одного действия не откатывает уже принятые: после принятого «Занял» отклонённое действие о
    /// несуществующем месте и конфликт «уже занимает место» не отменяют занятие первого места.
    /// </summary>
    [Fact]
    public async Task OutcomeOfOneActionDoesNotRollBackAcceptedOnes()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.RegisterAsync("ADM001");
        var first = await _host.AddSpotAsync();
        var second = await _host.AddSpotAsync();
        var accepted = OfflineOccupy(first, sequence: 1);
        var missing = OfflineOccupy(Guid.NewGuid(), sequence: 2);
        var conflict = OfflineOccupy(second, sequence: 3);

        var result = await _host.SubmitOfflineAsync(user.Id, accepted, missing, conflict);

        Assert.Equal(
            [
                new OfflineEventResultView(accepted.ClientEventId, SyncResult.Accepted, null),
                new OfflineEventResultView(missing.ClientEventId, SyncResult.Rejected, CoordinationErrorCodes.SpotNotFound),
                new OfflineEventResultView(conflict.ClientEventId, SyncResult.Conflict, CoordinationErrorCodes.AlreadyOccupying)
            ],
            result.Data!.Results);
        Assert.True((await _host.GetSpotAsync(user.Id, first)).IsMine);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, second)).Status);
    }

    /// <summary>Проверяет, что дата на устройстве приём не ограничивает: действие трёхдневной давности принято.</summary>
    [Fact]
    public async Task DeviceDateDoesNotLimitAcceptance()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();

        var outcome = await _host.SubmitOneOfflineAsync(user.Id, OfflineOccupy(spotId, deviceCreatedAt: Start.AddDays(-3)));

        Assert.Equal(SyncResult.Accepted, outcome.Result);
        Assert.True((await _host.GetSpotAsync(user.Id, spotId)).IsMine);
    }

    /// <summary>
    /// Проверяет, что принятое офлайн-«Занял» несёт последствия для броней, как онлайн: своя бронь сотрудника отменена.
    /// </summary>
    [Fact]
    public async Task AcceptedOfflineOccupyCancelsOwnBooking()
    {
        var user = await _host.RegisterAsync("EMP001");
        var heldSpot = await _host.AddSpotAsync();
        var otherSpot = await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(user.Id);

        var outcome = await _host.SubmitOneOfflineAsync(user.Id, OfflineOccupy(otherSpot));

        Assert.Equal(SyncResult.Accepted, outcome.Result);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        Assert.True((await _host.GetSpotAsync(user.Id, otherSpot)).IsMine);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, heldSpot)).Status);
    }

    /// <summary>
    /// Проверяет офлайн-конфликт: место занято другим, поэтому исход — конфликт с кодом <c>spot_not_free</c>; место не
    /// меняется; в истории OfflineConflictDetected со статусом Conflict, статусом места до и после и ссылкой на
    /// сохранённое действие; конфликт виден в списке открытых; уведомление и push получили все администраторы, а
    /// сотрудник — нет; сигнала карты нет.
    /// </summary>
    [Fact]
    public async Task ConflictKeepsSpotRecordsHistoryAndNotifiesEveryAdmin()
    {
        var firstAdmin = await _host.RegisterAsync("ADM001");
        var secondAdmin = await _host.RegisterAsync("ADM002");
        await _host.AddPushSubscriptionAsync(firstAdmin.Id);
        await _host.AddPushSubscriptionAsync(secondAdmin.Id);
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var mapUpdatesBefore = _host.MapUpdates.Updates.Count;
        var command = OfflineOccupy(spotId);
        _host.SetTime(Start.AddMinutes(7));

        var outcome = await _host.SubmitOneOfflineAsync(author.Id, command);

        Assert.Equal(new OfflineEventResultView(command.ClientEventId, SyncResult.Conflict, CoordinationErrorCodes.SpotNotFree), outcome);
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        var stored = await _host.FindOccupancyEventAsync(command.ClientEventId);
        Assert.Equal(SyncResult.Conflict, stored!.SyncResult);
        Assert.Equal(CoordinationErrorCodes.SpotNotFree, stored.ReasonCode);
        var entry = Assert.Single(await _host.GetConflictHistoryAsync());
        Assert.Equal(HistoryActionType.OfflineConflictDetected, entry.ActionType);
        Assert.Equal(HistoryStatus.Conflict, entry.Status);
        Assert.Equal(_host.ParkingId, entry.ParkingId);
        Assert.Equal(author.Id, entry.InitiatorUserId);
        Assert.Equal(Start.AddMinutes(7), entry.CreatedAt);
        Assert.Equal(stored.Id, entry.OccupancyDetails!.OccupancyEventId);
        Assert.Equal(SpotStatus.Occupied, entry.OccupancyDetails.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Occupied, entry.OccupancyDetails.NewSpotStatus);
        var conflict = Assert.Single(await _host.AllConflictsAsync(firstAdmin.Id, ConflictState.Open));
        Assert.Equal(entry.Id, conflict.HistoryId);
        foreach (var admin in new[] { firstAdmin, secondAdmin })
        {
            var notification = await _host.SingleNotificationOfAsync(admin.Id);
            Assert.Equal(NotificationType.ConflictDetected, notification.Type);
            Assert.Equal(spotId, notification.Spot?.SpotId);
            await _host.ProcessDueRetriesAsync();
            Assert.Single(_host.PushesTo(admin.Id));
        }

        Assert.Empty(await _host.NotificationsOfAsync(author.Id));
        Assert.Empty(await _host.NotificationsOfAsync(occupant.Id));
        Assert.Equal(mapUpdatesBefore, _host.MapUpdates.Updates.Count);
    }

    /// <summary>
    /// Проверяет коды причин конфликта: «Освободить» чужого места — <c>not_your_spot</c>, «Занял» закрытого места —
    /// <c>spot_unavailable</c>.
    /// </summary>
    [Fact]
    public async Task ConflictCarriesReasonCodeOfManualRules()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var occupied = await _host.AddSpotAsync();
        var closed = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupied);
        await _host.CloseSpotAsync(admin.Id, closed);

        var release = await _host.SubmitOneOfflineAsync(author.Id, OfflineRelease(occupied));
        var occupy = await _host.SubmitOneOfflineAsync(author.Id, OfflineOccupy(closed));

        Assert.Equal((SyncResult.Conflict, CoordinationErrorCodes.NotYourSpot), (release.Result, release.ReasonCode));
        Assert.Equal((SyncResult.Conflict, CoordinationErrorCodes.SpotUnavailable), (occupy.Result, occupy.ReasonCode));
    }

    /// <summary>
    /// Проверяет, что действие о несуществующем месте отклонено с <c>spot_not_found</c>, не сохраняется и не становится
    /// конфликтом; повтор оценивается заново и даёт тот же исход.
    /// </summary>
    [Fact]
    public async Task ActionAboutMissingSpotIsRejectedAndNotStored()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var user = await _host.RegisterAsync("EMP001");
        var command = OfflineOccupy(Guid.NewGuid());

        var first = await _host.SubmitOneOfflineAsync(user.Id, command);
        var repeat = await _host.SubmitOneOfflineAsync(user.Id, command);

        var expected = new OfflineEventResultView(command.ClientEventId, SyncResult.Rejected, CoordinationErrorCodes.SpotNotFound);
        Assert.Equal(expected, first);
        Assert.Equal(expected, repeat);
        Assert.Null(await _host.FindOccupancyEventAsync(command.ClientEventId));
        Assert.Empty(await _host.AllConflictsAsync(admin.Id));
        Assert.Empty(await _host.NotificationsOfAsync(admin.Id));
    }

    /// <summary>
    /// Проверяет повтор очереди после обрыва связи: те же исходы с теми же кодами причин, а повторно ничего не
    /// применяется — ни истории, ни уведомлений, ни push, ни сигналов карты; места не меняются.
    /// </summary>
    [Fact]
    public async Task RepeatedQueueReturnsSameOutcomesAndAppliesNothing()
    {
        var admin = await _host.RegisterAsync("ADM001");
        await _host.AddPushSubscriptionAsync(admin.Id);
        var occupant = await _host.RegisterAsync("EMP001");
        var user = await _host.RegisterAsync("EMP002");
        var free = await _host.AddSpotAsync();
        var taken = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, taken);
        var queue = new[]
        {
            OfflineOccupy(free, sequence: 1),
            OfflineRelease(taken, sequence: 2),
            OfflineOccupy(Guid.NewGuid(), sequence: 3)
        };
        var first = await _host.SubmitOfflineAsync(user.Id, queue);
        var historyAfterFirst = await _host.CountHistoryAsync();
        await _host.ProcessDueRetriesAsync();
        var pushesAfterFirst = _host.Pushes.Pushes.Count;
        var mapUpdatesAfterFirst = _host.MapUpdates.Updates.Count;
        _host.SetTime(Start.AddMinutes(10));

        var repeat = await _host.SubmitOfflineAsync(user.Id, queue);

        Assert.Equal(first.Data!.Results, repeat.Data!.Results);
        Assert.Equal(
            [SyncResult.Accepted, SyncResult.Conflict, SyncResult.Rejected],
            repeat.Data.Results.Select(outcome => outcome.Result));
        Assert.Equal(CoordinationErrorCodes.NotYourSpot, repeat.Data.Results[1].ReasonCode);
        Assert.Equal(historyAfterFirst, await _host.CountHistoryAsync());
        Assert.Single(await _host.NotificationsOfAsync(admin.Id));
        Assert.Equal(pushesAfterFirst, _host.Pushes.Pushes.Count);
        Assert.Equal(mapUpdatesAfterFirst, _host.MapUpdates.Updates.Count);
        Assert.Single(await _host.AllConflictsAsync(admin.Id));
        Assert.True((await _host.GetSpotAsync(user.Id, free)).IsMine);
        Assert.True((await _host.GetSpotAsync(occupant.Id, taken)).IsMine);
    }

    /// <summary>
    /// Проверяет, что идентификатор клиентского события чужого действия — другого пользователя, места или вида
    /// действия — отклонён с <c>validation_failed</c> и ничего не меняет.
    /// </summary>
    [Fact]
    public async Task ForeignClientEventIdIsRejectedWithValidationFailed()
    {
        var owner = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        var otherSpot = await _host.AddSpotAsync();
        var original = OfflineOccupy(spotId);
        await _host.SubmitOneOfflineAsync(owner.Id, original);

        var byOtherUser = await _host.SubmitOneOfflineAsync(other.Id, original);
        var onOtherSpot = await _host.SubmitOneOfflineAsync(owner.Id, original with { SpotId = otherSpot });
        var otherAction = await _host.SubmitOneOfflineAsync(owner.Id, original with { Action = OccupancyStatus.Release });

        foreach (var outcome in new[] { byOtherUser, onOtherSpot, otherAction })
            Assert.Equal(
                new OfflineEventResultView(original.ClientEventId, SyncResult.Rejected, CoordinationErrorCodes.ValidationFailed),
                outcome);
        Assert.True((await _host.GetSpotAsync(owner.Id, spotId)).IsMine);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(owner.Id, otherSpot)).Status);
    }

    /// <summary>Проверяет, что действие с пустым идентификатором клиентского события отклонено с <c>validation_failed</c>.</summary>
    [Fact]
    public async Task EmptyClientEventIdIsRejectedWithValidationFailed()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();

        var outcome = await _host.SubmitOneOfflineAsync(user.Id, OfflineOccupy(spotId, clientEventId: Guid.Empty));

        Assert.Equal((SyncResult.Rejected, CoordinationErrorCodes.ValidationFailed), (outcome.Result, outcome.ReasonCode));
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, spotId)).Status);
    }

    /// <summary>Проверяет, что очередь несуществующего пользователя не принимается: <c>unauthenticated</c>.</summary>
    [Fact]
    public async Task QueueOfMissingUserIsUnauthenticated()
    {
        var spotId = await _host.AddSpotAsync();

        var result = await _host.SubmitOfflineAsync(Guid.NewGuid(), OfflineOccupy(spotId));

        Assert.Equal(CoordinationErrorCodes.Unauthenticated, result.Error?.Code);
    }
}
