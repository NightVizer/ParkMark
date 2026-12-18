using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Offline;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;
using static ParkMark.Coordination.Tests.Infrastructure.TestOfflineActions;

namespace ParkMark.Coordination.Tests.Offline;

/// <summary>
/// Проверяет перепроверку открытого офлайн-конфликта после изменения места: конфликт текущего парковочного дня
/// применяется сам, если правила допускают действие; первым — зарегистрированный раньше, не больше одного на место за
/// сценарий; конфликт прошлого дня не оживает; конфликт ждёт ответа владельца на вопрос администратора.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ConflictRecheckTests(PostgresDatabase database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = CoordinationTestHost.StartTime;

    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>
    /// Проверяет автоматическое разрешение: место освободилось, и открытый конфликт «Занял» того же дня применился —
    /// место занял автор конфликта; в истории OfflineConflictResolved без инициатора со ссылкой на конфликт и на
    /// исходное действие и со статусами места; в списке конфликт разрешён автоматически; администраторы получили
    /// уведомление о разрешении; карта получила сигнал.
    /// </summary>
    [Fact]
    public async Task OpenConflictOfCurrentDayIsAppliedWhenSpotChanges()
    {
        var admin = await _host.RegisterAsync("ADM001");
        await _host.AddPushSubscriptionAsync(admin.Id);
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var command = OfflineOccupy(spotId);
        var conflict = await _host.RegisterConflictAsync(author.Id, command, admin.Id);
        _host.SetTime(Start.AddMinutes(20));

        await _host.ReleaseAsync(occupant.Id, spotId);

        Assert.True((await _host.GetSpotAsync(author.Id, spotId)).IsMine);
        var resolution = (await _host.GetConflictHistoryAsync())
            .Single(entry => entry.ActionType == HistoryActionType.OfflineConflictResolved);
        Assert.Null(resolution.InitiatorUserId);
        Assert.Equal(HistoryStatus.Succeeded, resolution.Status);
        Assert.Equal(Start.AddMinutes(20), resolution.CreatedAt);
        Assert.Equal(conflict.HistoryId, resolution.OccupancyDetails!.ResolvesHistoryId);
        var stored = await _host.FindOccupancyEventAsync(command.ClientEventId);
        Assert.Equal(stored!.Id, resolution.OccupancyDetails.OccupancyEventId);
        Assert.Equal(SpotStatus.Free, resolution.OccupancyDetails.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Occupied, resolution.OccupancyDetails.NewSpotStatus);
        var seen = await _host.GetConflictAsync(admin.Id, conflict.HistoryId);
        Assert.True(seen.Resolved);
        Assert.Equal(resolution.Id, seen.Resolution!.HistoryId);
        Assert.Equal(Start.AddMinutes(20), seen.Resolution.ResolvedAt);
        Assert.Null(seen.Resolution.ResolvedBy);
        Assert.Empty(await _host.AllConflictsAsync(admin.Id, ConflictState.Open));
        var notifications = await _host.NotificationsOfAsync(admin.Id);
        Assert.Contains(notifications, notification => notification.Type == NotificationType.ConflictResolved);
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(2, _host.PushesTo(admin.Id).Count);
        Assert.Contains(spotId, _host.MapUpdates.Updates[^1].SpotIds);
    }

    /// <summary>
    /// Проверяет, что из нескольких конфликтов места первым применяется зарегистрированный раньше, а остальные ждут
    /// следующего изменения места: место не достаётся двоим.
    /// </summary>
    [Fact]
    public async Task EarlierConflictIsAppliedFirstAndOthersWaitForNextChange()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var earlier = await _host.RegisterAsync("EMP002");
        var later = await _host.RegisterAsync("EMP003");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var laterConflictTime = Start.AddMinutes(2);
        var earlierConflict = await _host.RegisterOccupyConflictAsync(earlier.Id, spotId, admin.Id);
        _host.SetTime(laterConflictTime);
        var laterConflict = await _host.RegisterOccupyConflictAsync(later.Id, spotId, admin.Id);
        _host.SetTime(Start.AddMinutes(5));

        await _host.ReleaseAsync(occupant.Id, spotId);

        Assert.True((await _host.GetSpotAsync(earlier.Id, spotId)).IsMine);
        Assert.True((await _host.GetConflictAsync(admin.Id, earlierConflict.HistoryId)).Resolved);
        Assert.False((await _host.GetConflictAsync(admin.Id, laterConflict.HistoryId)).Resolved);

        _host.SetTime(Start.AddMinutes(8));
        await _host.ReleaseAsync(earlier.Id, spotId);

        Assert.True((await _host.GetSpotAsync(later.Id, spotId)).IsMine);
        Assert.True((await _host.GetConflictAsync(admin.Id, laterConflict.HistoryId)).Resolved);
    }

    /// <summary>
    /// Проверяет, что конфликт, который правила всё ещё не допускают, остаётся открытым: место освободилось, но автор
    /// уже занимает другое место.
    /// </summary>
    [Fact]
    public async Task ConflictStillDeniedByRulesStaysOpen()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        var ownSpot = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);
        await _host.OccupyAsync(author.Id, ownSpot);

        await _host.ReleaseAsync(occupant.Id, spotId);

        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(author.Id, spotId)).Status);
        Assert.False((await _host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolved);
    }

    /// <summary>
    /// Проверяет, что конфликт прошлого парковочного дня не оживает: место освободилось на следующий день, но автор его
    /// не получает, конфликт остаётся администратору.
    /// </summary>
    [Fact]
    public async Task ConflictOfPreviousDayDoesNotRevive()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);
        _host.SetTime(TestNightActions.FirstMidnight.AddHours(10));

        await _host.ReleaseAsync(occupant.Id, spotId);

        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(author.Id, spotId)).Status);
        Assert.False((await _host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolved);
    }

    /// <summary>
    /// Проверяет, что принятое офлайн-действие тоже перепроверяет конфликты своего места: офлайн-«Освободить»
    /// владельца отдаёт место автору открытого конфликта.
    /// </summary>
    [Fact]
    public async Task AcceptedOfflineActionRechecksConflictsOfItsSpot()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var conflict = await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);

        var outcome = await _host.SubmitOneOfflineAsync(occupant.Id, OfflineRelease(spotId));

        Assert.Equal(SyncResult.Accepted, outcome.Result);
        Assert.True((await _host.GetSpotAsync(author.Id, spotId)).IsMine);
        Assert.True((await _host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolved);
    }

    /// <summary>
    /// Проверяет, что конфликт ждёт ответа владельца на вопрос администратора о том же занятии: место изменилось
    /// (закрыто), действие правилами допустимо, но вопрос открыт — конфликт остаётся открытым, место не меняется.
    /// Готовится так: из двух конфликтов автора первый («Занял») отдаёт ему место, второй («Освободить») ждёт
    /// следующего изменения; затем администратор задаёт автору вопрос.
    /// </summary>
    [Fact]
    public async Task ConflictWaitsWhileAdminQuestionAboutSameOccupancyIsOpen()
    {
        var (admin, author, spotId, releaseConflict) = await PrepareOwnersReleaseConflictAsync();
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        await _host.CloseSpotAsync(admin.Id, spotId);

        Assert.True((await _host.GetSpotAsync(author.Id, spotId)).IsMine);
        Assert.False((await _host.GetConflictAsync(admin.Id, releaseConflict.HistoryId)).Resolved);
    }

    /// <summary>
    /// Контроль к предыдущему тесту: без вопроса администратора то же изменение места разрешает конфликт
    /// «Освободить» — место автора освобождается.
    /// </summary>
    [Fact]
    public async Task WithoutAdminQuestionSameChangeResolvesReleaseConflict()
    {
        var (admin, author, spotId, releaseConflict) = await PrepareOwnersReleaseConflictAsync();

        await _host.CloseSpotAsync(admin.Id, spotId);

        Assert.False((await _host.GetSpotAsync(author.Id, spotId)).IsMine);
        Assert.True((await _host.GetConflictAsync(admin.Id, releaseConflict.HistoryId)).Resolved);
    }

    /// <summary>
    /// Проверяет, что офлайн-«Освободить», отмеченное до того, как сотрудник занял место, не снимает это более позднее
    /// занятие (Р9): сотрудник занял место онлайн, перепроверка конфликт не разрешила, занятие на месте, конфликт открыт
    /// для администратора, уведомления «конфликт разрешён» нет.
    /// </summary>
    [Fact]
    public async Task ReleaseMadeBeforeOccupancyDoesNotEndIt()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var author = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var conflict = await _host.RegisterConflictAsync(author.Id, OfflineRelease(spotId), admin.Id);
        _host.SetTime(Start.AddMinutes(10));

        await _host.OccupyAsync(author.Id, spotId);

        Assert.True((await _host.GetSpotAsync(author.Id, spotId)).IsMine);
        Assert.False((await _host.GetConflictAsync(admin.Id, conflict.HistoryId)).Resolved);
        Assert.DoesNotContain(
            await _host.GetConflictHistoryAsync(),
            entry => entry.ActionType == HistoryActionType.OfflineConflictResolved);
        Assert.DoesNotContain(
            await _host.NotificationsOfAsync(admin.Id),
            notification => notification.Type == NotificationType.ConflictResolved);
    }

    /// <summary>
    /// Готовит открытый конфликт «Освободить» автора, который уже занимает место: место занято другим, автор
    /// регистрирует конфликт «Занял», затем конфликт «Освободить» с временем устройства после того, как место ему
    /// достанется (часы устройства спешат: иначе действие сделано раньше занятия и само не разрешится, Р9); место
    /// освобождается, и первый конфликт отдаёт место автору, а второй ждёт (не больше одного разрешения на место за
    /// сценарий).
    /// </summary>
    private async Task<(ProfileView Admin, ProfileView Author, Guid SpotId, ConflictView ReleaseConflict)>
        PrepareOwnersReleaseConflictAsync()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);
        _host.SetTime(Start.AddMinutes(1));
        var releaseConflict = await _host.RegisterConflictAsync(
            author.Id, OfflineRelease(spotId, deviceCreatedAt: Start.AddMinutes(2)), admin.Id);
        _host.SetTime(Start.AddMinutes(2));
        await _host.ReleaseAsync(occupant.Id, spotId);
        if (!(await _host.GetSpotAsync(author.Id, spotId)).IsMine)
            throw new InvalidOperationException("Первый конфликт автора не отдал ему место.");
        if ((await _host.GetConflictAsync(admin.Id, releaseConflict.HistoryId)).Resolved)
            throw new InvalidOperationException("Второй конфликт разрешился в том же сценарии.");

        _host.SetTime(Start.AddMinutes(3));
        return (admin, author, spotId, releaseConflict);
    }
}
