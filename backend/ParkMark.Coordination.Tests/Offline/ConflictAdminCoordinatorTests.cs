using ParkMark.Coordination.Offline;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;
using ParkMark.Models.Entity;
using static ParkMark.Coordination.Tests.Infrastructure.TestOfflineActions;

namespace ParkMark.Coordination.Tests.Offline;

/// <summary>
/// Проверяет разбор офлайн-конфликтов администратором <see cref="IConflictAdminCoordinator"/>: список (открытые,
/// разрешённые, все, постранично) и решение без исправления места и с ним, отказы и гонку двух решений.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ConflictAdminCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = CoordinationTestHost.StartTime;

    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>Проверяет, что список конфликтов и решение по конфликту доступны только администратору: <c>forbidden</c>.</summary>
    [Fact]
    public async Task OnlyAdminListsAndResolvesConflicts()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);

        var list = await _host.ListConflictsAsync(author.Id);
        var resolve = await _host.ResolveConflictAsync(author.Id, conflict.HistoryId);

        Assert.Equal(CoordinationErrorCodes.Forbidden, list.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.Forbidden, resolve.Error?.Code);
        Assert.False((await _host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolved);
    }

    /// <summary>
    /// Проверяет список: открытые, разрешённые или все, новые первыми; у конфликта — время регистрации, действие, код
    /// причины, автор, место и разрешение: кем разрешён (администратор) или разрешён автоматически.
    /// </summary>
    [Fact]
    public async Task ListShowsOpenResolvedOrAllWithAuthorSpotActionAndResolution()
    {
        var admin = await _host.RegisterAsync("ADM001", firstName: "Анна", lastName: "Админова");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002", firstName: "Пётр", lastName: "Петров");
        var autoSpot = await _host.AddSpotAsync();
        var manualSpot = await _host.AddSpotAsync();
        var openSpot = await _host.AddSpotAsync();
        var other = await _host.RegisterAsync("EMP003");
        await _host.OccupyAsync(occupant.Id, autoSpot);
        await _host.OccupyAsync(other.Id, manualSpot);
        var auto = await _host.RegisterOccupyConflictAsync(author.Id, autoSpot, admin.Id);
        _host.SetTime(Start.AddMinutes(1));
        var manual = await _host.RegisterConflictAsync(author.Id, OfflineRelease(manualSpot), admin.Id);
        _host.SetTime(Start.AddMinutes(2));
        var open = await _host.RegisterConflictAsync(author.Id, OfflineRelease(openSpot), admin.Id);
        _host.SetTime(Start.AddMinutes(3));
        await _host.ReleaseAsync(occupant.Id, autoSpot);
        _host.SetTime(Start.AddMinutes(4));
        await _host.ResolveConflictAsync(admin.Id, manual.HistoryId);

        var all = await _host.AllConflictsAsync(admin.Id);
        var opened = await _host.AllConflictsAsync(admin.Id, ConflictState.Open);
        var resolved = await _host.AllConflictsAsync(admin.Id, ConflictState.Resolved);

        Assert.Equal([open.HistoryId, manual.HistoryId, auto.HistoryId], all.Select(conflict => conflict.HistoryId));
        Assert.Equal([open.HistoryId], opened.Select(conflict => conflict.HistoryId));
        Assert.Equal([manual.HistoryId, auto.HistoryId], resolved.Select(conflict => conflict.HistoryId));
        var openView = opened.Single();
        Assert.Equal(Start.AddMinutes(2), openView.CreatedAt);
        Assert.Equal(OccupancyStatus.Release, openView.Action);
        Assert.Equal(CoordinationErrorCodes.NotYourSpot, openView.ReasonCode);
        Assert.Equal(openSpot, openView.Spot.SpotId);
        Assert.Equal(author.Id, openView.User!.Id);
        Assert.Equal("Петров Пётр", openView.User.FullName);
        Assert.False(openView.Resolved);
        Assert.Null(openView.Resolution);
        var manualView = resolved[0];
        Assert.True(manualView.Resolved);
        Assert.Equal(Start.AddMinutes(4), manualView.Resolution!.ResolvedAt);
        Assert.Equal(admin.Id, manualView.Resolution.ResolvedBy!.Id);
        Assert.Equal("Админова Анна", manualView.Resolution.ResolvedBy.FullName);
        Assert.Equal(TestOfflineActions.Reason, manualView.Resolution.Reason);
        var autoView = resolved[1];
        Assert.Equal(Start.AddMinutes(3), autoView.Resolution!.ResolvedAt);
        Assert.Null(autoView.Resolution.ResolvedBy);
        Assert.Null(autoView.Resolution.Reason);
        Assert.Equal(SpotStatus.Occupied, autoView.Spot.Status);
    }

    /// <summary>
    /// Проверяет постраничный список: страница заданного размера и курсор следующей; последняя страница без курсора;
    /// размер меньше 1 и испорченный курсор — <c>validation_failed</c>.
    /// </summary>
    [Fact]
    public async Task ListIsPaged()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var authors = new[] { "EMP002", "EMP003", "EMP004" };
        var registered = new List<Guid>();
        for (var i = 0; i < authors.Length; i++)
        {
            _host.SetTime(Start.AddMinutes(i));
            var author = await _host.RegisterAsync(authors[i]);
            registered.Add((await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id)).HistoryId);
        }

        var first = await _host.ListConflictsAsync(admin.Id, limit: 2);
        var second = await _host.ListConflictsAsync(admin.Id, cursor: first.Data!.NextCursor, limit: 2);
        var zero = await _host.ListConflictsAsync(admin.Id, limit: 0);
        var broken = await _host.ListConflictsAsync(admin.Id, cursor: "испорчен", limit: 2);

        Assert.Equal([registered[2], registered[1]], first.Data.Items.Select(conflict => conflict.HistoryId));
        Assert.NotNull(first.Data.NextCursor);
        Assert.Equal([registered[0]], second.Data!.Items.Select(conflict => conflict.HistoryId));
        Assert.Null(second.Data.NextCursor);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, zero.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, broken.Error?.Code);
    }

    /// <summary>
    /// Проверяет решение без исправления: конфликт закрыт администратором с причиной; место не меняется; в истории
    /// OfflineConflictResolved от имени администратора со ссылкой на конфликт и на исходное действие, без ссылки на
    /// исправление; уведомлений о ручном разрешении нет; сигнала карты нет.
    /// </summary>
    [Fact]
    public async Task ResolvingWithoutCorrectionClosesConflictAndKeepsSpot()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var command = OfflineOccupy(spotId);
        var conflict = await _host.RegisterConflictAsync(author.Id, command, admin.Id);
        var mapUpdatesBefore = _host.MapUpdates.Updates.Count;
        _host.SetTime(Start.AddMinutes(9));

        var result = await _host.ResolveConflictAsync(admin.Id, conflict.HistoryId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var view = result.Data!;
        Assert.Equal(conflict.HistoryId, view.HistoryId);
        Assert.True(view.Resolved);
        Assert.Equal(admin.Id, view.Resolution!.ResolvedBy!.Id);
        Assert.Equal(TestOfflineActions.Reason, view.Resolution.Reason);
        Assert.Null(view.Resolution.CorrectionHistoryId);
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        var entry = await _host.GetHistoryEntryAsync(view.Resolution.HistoryId);
        Assert.Equal(HistoryActionType.OfflineConflictResolved, entry.ActionType);
        Assert.Equal(admin.Id, entry.InitiatorUserId);
        Assert.Equal(Start.AddMinutes(9), entry.CreatedAt);
        Assert.Equal(conflict.HistoryId, entry.OccupancyDetails!.ResolvesHistoryId);
        Assert.Equal((await _host.FindOccupancyEventAsync(command.ClientEventId))!.Id, entry.OccupancyDetails.OccupancyEventId);
        Assert.Equal(TestOfflineActions.Reason, entry.OccupancyDetails.ResolutionReason);
        Assert.Null(entry.OccupancyDetails.CorrectionHistoryId);
        Assert.Equal(
            [NotificationType.ConflictDetected],
            (await _host.NotificationsOfAsync(admin.Id)).Select(notification => notification.Type));
        Assert.Equal(mapUpdatesBefore, _host.MapUpdates.Updates.Count);
        Assert.Empty(await _host.AllConflictsAsync(admin.Id, ConflictState.Open));
    }

    /// <summary>
    /// Проверяет уведомление о ручном разрешении (Р10): второй администратор получает «Офлайн-конфликт разрешён» со
    /// ссылкой на место и push, а разрешивший — нет.
    /// </summary>
    [Fact]
    public async Task ManualResolutionNotifiesOtherAdminsButNotResolver()
    {
        var resolver = await _host.RegisterAsync("ADM001");
        var other = await _host.RegisterAsync("ADM002");
        await _host.AddPushSubscriptionAsync(resolver.Id);
        await _host.AddPushSubscriptionAsync(other.Id);
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, resolver.Id);
        _host.SetTime(Start.AddMinutes(9));

        var result = await _host.ResolveConflictAsync(resolver.Id, conflict.HistoryId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            [NotificationType.ConflictDetected],
            (await _host.NotificationsOfAsync(resolver.Id)).Select(notification => notification.Type));
        var resolved = Assert.Single(
            await _host.NotificationsOfAsync(other.Id),
            notification => notification.Type == NotificationType.ConflictResolved);
        Assert.Equal(spotId, resolved.Spot?.SpotId);
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(
            [NotificationType.ConflictDetected],
            _host.PushesTo(resolver.Id).Select(push => push.Message.Type));
        Assert.Equal(
            [NotificationType.ConflictDetected, NotificationType.ConflictResolved],
            _host.PushesTo(other.Id).Select(push => push.Message.Type));
    }

    /// <summary>
    /// Проверяет исправление «Назначить»: место отдаётся автору конфликта; исправление записано отдельной записью
    /// AdminCorrection с причиной и получателем, а решение ссылается на неё. Конфликт прошлого дня не оживает, поэтому
    /// освободившееся место назначает администратор.
    /// </summary>
    [Fact]
    public async Task AssignCorrectionGivesSpotToConflictAuthorAndIsLinked()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);
        _host.SetTime(TestNightActions.FirstMidnight.AddHours(9));
        await _host.ReleaseAsync(occupant.Id, spotId);

        var result = await _host.ResolveConflictAsync(admin.Id, conflict.HistoryId, AdminActionKind.Assign);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.True((await _host.GetSpotAsync(author.Id, spotId)).IsMine);
        var correctionId = result.Data!.Resolution!.CorrectionHistoryId!.Value;
        var correction = await _host.GetHistoryEntryAsync(correctionId);
        Assert.Equal(HistoryActionType.AdminCorrection, correction.ActionType);
        Assert.Equal(admin.Id, correction.InitiatorUserId);
        Assert.Equal(author.Id, correction.AdminDetails!.AffectedUserId);
        Assert.Equal(TestOfflineActions.Reason, correction.AdminDetails.Reason);
        var resolution = await _host.GetHistoryEntryAsync(result.Data.Resolution.HistoryId);
        Assert.Equal(correctionId, resolution.OccupancyDetails!.CorrectionHistoryId);
        Assert.Equal(SpotStatus.Free, resolution.OccupancyDetails.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Occupied, resolution.OccupancyDetails.NewSpotStatus);
        Assert.Equal(correctionId, (await _host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolution!.CorrectionHistoryId);
    }

    /// <summary>
    /// Проверяет, что исправление не разрешает этот же конфликт автоматически: «Открыть» делает закрытое место
    /// доступным, но автор его не получает, а конфликт закрыт решением администратора со ссылкой на исправление.
    /// </summary>
    [Fact]
    public async Task CorrectionDoesNotResolveSameConflictAutomatically()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var author = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.CloseSpotAsync(admin.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);

        var result = await _host.ResolveConflictAsync(admin.Id, conflict.HistoryId, AdminActionKind.Reopen);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var spot = await _host.GetSpotAsync(author.Id, spotId);
        Assert.True(spot.IsActive);
        Assert.Equal(SpotStatus.Free, spot.Status);
        Assert.Equal(admin.Id, result.Data!.Resolution!.ResolvedBy!.Id);
        Assert.NotNull(result.Data.Resolution.CorrectionHistoryId);
        var resolutions = (await _host.GetConflictHistoryAsync())
            .Where(entry => entry.ActionType == HistoryActionType.OfflineConflictResolved);
        Assert.Single(resolutions);
    }

    /// <summary>
    /// Проверяет, что исправление места может разрешить автоматически другой конфликт того же места: «Открыть» по
    /// одному конфликту отдаёт место автору другого, более раннего конфликта.
    /// </summary>
    [Fact]
    public async Task CorrectionMayResolveOtherConflictOfSameSpot()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var first = await _host.RegisterAsync("EMP001");
        var second = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.CloseSpotAsync(admin.Id, spotId);
        var other = await _host.RegisterOccupyConflictAsync(first.Id, spotId, admin.Id);
        _host.SetTime(Start.AddMinutes(1));
        var resolved = await _host.RegisterOccupyConflictAsync(second.Id, spotId, admin.Id);

        await _host.ResolveConflictAsync(admin.Id, resolved.HistoryId, AdminActionKind.Reopen);

        Assert.True((await _host.GetSpotAsync(first.Id, spotId)).IsMine);
        var otherView = await _host.GetConflictAsync(admin.Id, other.HistoryId);
        Assert.True(otherView.Resolved);
        Assert.Null(otherView.Resolution!.ResolvedBy);
    }

    /// <summary>Проверяет, что повторное решение по разрешённому конфликту — <c>conflict_already_resolved</c>, без второй записи.</summary>
    [Fact]
    public async Task ResolvingResolvedConflictIsRefused()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);
        await _host.ResolveConflictAsync(admin.Id, conflict.HistoryId);

        var repeat = await _host.ResolveConflictAsync(admin.Id, conflict.HistoryId, AdminActionKind.ReleaseWithoutAsking);

        Assert.Equal(CoordinationErrorCodes.ConflictAlreadyResolved, repeat.Error?.Code);
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        Assert.Single(
            await _host.GetConflictHistoryAsync(),
            entry => entry.ActionType == HistoryActionType.OfflineConflictResolved);
    }

    /// <summary>
    /// Проверяет, что решение по несуществующему конфликту и по записи истории, которая не конфликт, —
    /// <c>conflict_not_found</c>.
    /// </summary>
    [Fact]
    public async Task ResolvingMissingConflictIsRefused()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var spotId = await _host.AddSpotAsync();
        var close = await _host.CloseSpotAsync(admin.Id, spotId);

        var missing = await _host.ResolveConflictAsync(admin.Id, Guid.NewGuid());
        var notConflict = await _host.ResolveConflictAsync(admin.Id, close.Data!.HistoryId);

        Assert.Equal(CoordinationErrorCodes.ConflictNotFound, missing.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ConflictNotFound, notConflict.Error?.Code);
    }

    /// <summary>Проверяет, что причина обязательна: пустая — <c>validation_failed</c>, конфликт остаётся открытым.</summary>
    [Fact]
    public async Task ResolvingWithoutReasonIsRefused()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);

        var empty = await _host.ResolveConflictAsync(admin.Id, conflict.HistoryId, reason: " ");
        var withCorrection = await _host.ResolveConflictAsync(
            admin.Id, conflict.HistoryId, AdminActionKind.ReleaseWithoutAsking, reason: "");

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, empty.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, withCorrection.Error?.Code);
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        Assert.False((await _host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolved);
    }

    /// <summary>
    /// Проверяет недопустимое исправление: «Открыть» открытое место ничего не меняет — <c>transition_not_allowed</c>;
    /// конфликт остаётся открытым, исправление не записано.
    /// </summary>
    [Fact]
    public async Task CorrectionWithoutTransitionIsRefused()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);

        var result = await _host.ResolveConflictAsync(admin.Id, conflict.HistoryId, AdminActionKind.Reopen);

        Assert.Equal(CoordinationErrorCodes.TransitionNotAllowed, result.Error?.Code);
        Assert.False((await _host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolved);
        Assert.Empty(await _host.GetAdminHistoryAsync());
    }

    /// <summary>
    /// Проверяет, что исправление «Освободить» с вопросом владельцу при уже открытом вопросе о том же занятии ничего не
    /// меняет — <c>transition_not_allowed</c>: решение не ссылается на чужой прежний вопрос, конфликт остаётся открытым.
    /// </summary>
    [Fact]
    public async Task AskingOwnerAgainAsCorrectionIsRefused()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        var result = await _host.ResolveConflictAsync(admin.Id, conflict.HistoryId, AdminActionKind.Release);

        Assert.Equal(CoordinationErrorCodes.TransitionNotAllowed, result.Error?.Code);
        Assert.False((await _host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolved);
        Assert.Single(await _host.GetAdminHistoryAsync());
    }

    /// <summary>
    /// Проверяет, что исправление «Назначить» места для людей с инвалидностью автору без метки —
    /// <c>spot_not_allowed</c>, конфликт остаётся открытым.
    /// </summary>
    [Fact]
    public async Task AssignCorrectionOfSpotNotAllowedForAuthorIsRefused()
    {
        var spot = new ParkingSpot("A1", [SpotTag.Invalid]);
        await using var host = await CoordinationTestHost.StartAsync(database, initialSpots: [spot]);
        var admin = await host.RegisterAsync("ADM001");
        var author = await host.RegisterAsync("EMP001");
        var conflict = await host.RegisterOccupyConflictAsync(author.Id, spot.Id, admin.Id);

        var result = await host.ResolveConflictAsync(admin.Id, conflict.HistoryId, AdminActionKind.Assign);

        Assert.Equal(CoordinationErrorCodes.SpotNotAllowed, conflict.ReasonCode);
        Assert.Equal(CoordinationErrorCodes.SpotNotAllowed, result.Error?.Code);
        Assert.False((await host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolved);
    }

    /// <summary>
    /// Проверяет гонку: два одновременных решения по одному конфликту дают одно разрешение, второе получает
    /// <c>conflict_already_resolved</c>.
    /// </summary>
    [Fact]
    public async Task OfTwoConcurrentResolutionsExactlyOneSucceeds()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var secondAdmin = await _host.RegisterAsync("ADM002");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);

        var results = await Task.WhenAll(
            Task.Run(() => _host.ResolveConflictAsync(admin.Id, conflict.HistoryId)),
            Task.Run(() => _host.ResolveConflictAsync(secondAdmin.Id, conflict.HistoryId)));

        Assert.Single(results, result => result.Outcome == ScenarioOutcome.Succeeded);
        Assert.Single(results, result => result.Error?.Code == CoordinationErrorCodes.ConflictAlreadyResolved);
        Assert.Single(
            await _host.GetConflictHistoryAsync(),
            entry => entry.ActionType == HistoryActionType.OfflineConflictResolved);
    }
}
