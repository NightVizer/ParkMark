using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;
using static ParkMark.Coordination.Tests.Infrastructure.TestNightActions;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Проверяет смену парковочного дня <see cref="IParkingDayCoordinator"/>: задание полуночи появляется само, в полночь
/// занятия помечаются «под вопросом» и владельцы получают ночной вопрос, повтор той же полуночи ничего не меняет, а после
/// простоя выполняется одна пропущенная полночь.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ParkingDayCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    private static readonly DateTimeOffset SecondMidnight = FirstMidnight.AddDays(1);

    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>
    /// Проверяет, что первое задание полуночи обработка ставит сама: до полуночи проход ничего не делает, а в полночь
    /// выполняет одно задание без отдельного вызова при старте.
    /// </summary>
    [Fact]
    public async Task FirstRunSchedulesNearestMidnightItself()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);

        var beforeMidnight = await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight.AddTicks(-1));
        var justBefore = await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);
        var atMidnight = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(0, 0, 0), beforeMidnight);
        Assert.Equal(new DueRunReport(0, 0, 0), justBefore);
        Assert.Equal(new DueRunReport(1, 0, 0), atMidnight);
        Assert.Equal(SpotStatus.Questioned, (await _host.GetSpotAsync(user.Id, spotId)).Status);
    }

    /// <summary>
    /// Проверяет отметку «под вопросом»: место занято тем же сотрудником, в истории NightQuestioned без инициатора со
    /// статусами до и после, владельцу уходит ночной вопрос с экраном ночной проверки, карта получает сигнал.
    /// </summary>
    [Fact]
    public async Task OccupancyAtMidnightIsQuestionedAndOwnerAsked()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        await _host.ProcessDueMidnightsAsync();
        var signalsBefore = _host.MapUpdates.Updates.Count;
        _host.SetTime(FirstMidnight.AddMinutes(1));

        var report = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        var spot = await _host.GetSpotAsync(user.Id, spotId);
        Assert.Equal(SpotStatus.Questioned, spot.Status);
        Assert.True(spot.IsMine);
        var questioned = Assert.Single(await _host.GetNightHistoryAsync(spotId));
        Assert.Equal(HistoryActionType.NightQuestioned, questioned.ActionType);
        Assert.Null(questioned.InitiatorUserId);
        Assert.Equal(_host.ParkingId, questioned.ParkingId);
        Assert.Equal(FirstMidnight.AddMinutes(1), questioned.CreatedAt);
        Assert.Equal(SpotStatus.Occupied, questioned.OccupancyDetails!.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Questioned, questioned.OccupancyDetails.NewSpotStatus);
        var notification = Assert.Single(await _host.NotificationsOfAsync(user.Id));
        Assert.Equal(NotificationType.NightConfirmationRequested, notification.Type);
        Assert.Equal(spotId, notification.Spot?.SpotId);
        await _host.ProcessDueRetriesAsync();
        var push = Assert.Single(_host.PushesTo(user.Id));
        Assert.Equal(NotificationType.NightConfirmationRequested, push.Message.Type);
        Assert.Equal($"/notifications/{notification.Id:D}", push.Message.Url);
        var signal = Assert.Single(_host.MapUpdates.Updates.Skip(signalsBefore));
        Assert.Equal([spotId], signal.SpotIds);
    }

    /// <summary>
    /// Проверяет, что занятие, начатое ровно в полночь, и свободное место не проверяются: ни отметки, ни истории, ни
    /// уведомления.
    /// </summary>
    [Fact]
    public async Task OccupancyFromMidnightAndFreeSpotAreNotChecked()
    {
        var user = await _host.RegisterAsync("EMP001");
        var lateSpotId = await _host.AddSpotAsync();
        var freeSpotId = await _host.AddSpotAsync();
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);
        await _host.OccupyAsync(user.Id, lateSpotId);

        var report = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        Assert.Equal(SpotStatus.Occupied, (await _host.GetSpotAsync(user.Id, lateSpotId)).Status);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(user.Id, freeSpotId)).Status);
        Assert.Empty(await _host.GetNightHistoryAsync(lateSpotId));
        Assert.Empty(await _host.GetNightHistoryAsync(freeSpotId));
        Assert.Empty(await _host.NotificationsOfAsync(user.Id));
    }

    /// <summary>
    /// Проверяет, что без ответа место спрашивается снова в следующую полночь: вторая запись NightQuestioned со
    /// статусом «под вопросом» до и после и второй ночной вопрос.
    /// </summary>
    [Fact]
    public async Task UnansweredSpotIsAskedAgainNextMidnight()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(SecondMidnight);

        var report = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        var history = await _host.GetNightHistoryAsync(spotId);
        Assert.Equal(2, history.Count);
        Assert.Equal(SpotStatus.Questioned, history[1].OccupancyDetails!.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Questioned, history[1].OccupancyDetails!.NewSpotStatus);
        Assert.Equal(
            [NotificationType.NightConfirmationRequested, NotificationType.NightConfirmationRequested],
            (await _host.NotificationsOfAsync(user.Id)).Select(notification => notification.Type));
    }

    /// <summary>
    /// Проверяет, что повтор той же полуночи ничего не меняет — ни второй записи, ни второго уведомления — и во вторую
    /// ночь без ответа. Второе задание на одну полночь сценарием не создать, поэтому оно кладётся через репозиторий.
    /// </summary>
    [Fact]
    public async Task RepeatedSecondMidnightChangesNothing()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);
        await _host.ProcessDueMidnightsAsync();
        await _host.AddMidnightTriggerAsync(SecondMidnight);
        _host.SetTime(SecondMidnight);

        var report = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(2, 0, 0), report);
        Assert.Equal(2, (await _host.GetNightHistoryAsync(spotId)).Count);
        Assert.Equal(2, (await _host.NotificationsOfAsync(user.Id)).Count);
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(2, _host.PushesTo(user.Id).Count);
    }

    /// <summary>
    /// Проверяет, что после простоя выполняется одна пропущенная полночь — последняя наступившая, а не та, на которую
    /// стояло задание: спрашиваются и занятия, начатые во время простоя до неё. Следующее задание ставится на ближайшую
    /// полночь после текущего момента.
    /// </summary>
    [Fact]
    public async Task AfterDowntimeOnlyLatestMissedMidnightRuns()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        var duringDowntimeSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight.AddDays(1).AddHours(10));
        await _host.OccupyAsync(other.Id, duringDowntimeSpotId);
        _host.SetTime(FirstMidnight.AddDays(3).AddHours(5));

        var afterDowntime = await _host.ProcessDueMidnightsAsync();
        var again = await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight.AddDays(4).AddTicks(-1));
        var beforeNext = await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight.AddDays(4));
        var next = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), afterDowntime);
        Assert.Equal(new DueRunReport(0, 0, 0), again);
        Assert.Equal(new DueRunReport(0, 0, 0), beforeNext);
        Assert.Equal(new DueRunReport(1, 0, 0), next);
        Assert.Equal(2, (await _host.GetNightHistoryAsync(spotId)).Count);
        Assert.Equal(2, (await _host.NotificationsOfAsync(user.Id)).Count);
        Assert.Equal(2, (await _host.GetNightHistoryAsync(duringDowntimeSpotId)).Count);
    }

    /// <summary>
    /// Проверяет, что ночной вопрос после простоя задан в последнюю полночь: повтор этой же полуночи (второе задание
    /// кладётся через репозиторий) ничего не меняет — ни второй записи, ни второго уведомления.
    /// </summary>
    [Fact]
    public async Task QuestionAfterDowntimeBelongsToLatestMidnight()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight.AddDays(3).AddHours(5));
        await _host.ProcessDueMidnightsAsync();
        await _host.AddMidnightTriggerAsync(FirstMidnight.AddDays(3));

        var repeated = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), repeated);
        Assert.Single(await _host.GetNightHistoryAsync(spotId));
        Assert.Single(await _host.NotificationsOfAsync(user.Id));
    }

    /// <summary>
    /// Проверяет, что каждая полночь обрабатывается в своей транзакции: сломанное задание — полночь другой парковки —
    /// журналируется, не мешает своей полуночи и остаётся ожидающим: следующий запуск его откладывает, а через минуту
    /// оно пробуется снова.
    /// </summary>
    [Fact]
    public async Task FailedMidnightIsLoggedAndStaysPending()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        var otherParking = new Parking("Другая парковка", "Europe/Moscow", "Ул. Другая, 2");
        await _host.SeedAsync(services => services.GetRequiredService<IParkingRepository>().AddAsync(otherParking));
        await _host.ProcessDueMidnightsAsync();
        await _host.AddMidnightTriggerAsync(FirstMidnight.AddSeconds(-1), otherParking.Id);
        _host.SetTime(FirstMidnight);

        var first = await _host.ProcessDueMidnightsAsync();
        var second = await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight.AddMinutes(1));
        var afterDelay = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(1, 0, 1), first);
        Assert.Equal(new DueRunReport(0, 0, 0), second);
        Assert.Equal(new DueRunReport(0, 0, 1), afterDelay);
        Assert.Equal(SpotStatus.Questioned, (await _host.GetSpotAsync(user.Id, spotId)).Status);
        var failures = WithCode(_host, "parking-day.midnight-failed");
        Assert.Equal(2, failures.Length);
        Assert.All(failures, entry =>
        {
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.NotNull(entry.Properties.GetValueOrDefault("JobId"));
        });
    }

    /// <summary>
    /// Проверяет, что каждое место проверяется в своей транзакции (Р1 п.2): испорченное место — занято без момента
    /// занятия — пишется в журнал событием <c>parking-day.midnight-spot-failed</c> с причиной и не откатывает
    /// остальные. Полночь с упавшим местом не считается выполненной (ВР17): задание остаётся ожидающим.
    /// </summary>
    [Fact]
    public async Task BrokenSpotIsLoggedWithReasonAndOtherSpotsAreStillAsked()
    {
        var user = await _host.RegisterAsync("EMP001");
        var brokenOwner = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        var brokenSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        await _host.OccupyAsync(brokenOwner.Id, brokenSpotId);
        await BreakOccupancyAsync(brokenSpotId);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);

        var report = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(0, 0, 1), report);
        Assert.Equal(SpotStatus.Questioned, (await _host.GetSpotAsync(user.Id, spotId)).Status);
        Assert.Single(await _host.GetNightHistoryAsync(spotId));
        Assert.Single(await _host.NotificationsOfAsync(user.Id));
        Assert.Empty(await _host.GetNightHistoryAsync(brokenSpotId));
        Assert.Empty(await _host.NotificationsOfAsync(brokenOwner.Id));
        Assert.Single(WithCode(_host, "parking-day.midnight-failed"));
        var failure = Assert.Single(WithCode(_host, "parking-day.midnight-spot-failed"));
        Assert.Equal(LogLevel.Error, failure.Level);
        Assert.Equal(brokenSpotId, failure.Properties.GetValueOrDefault("SpotId"));
        Assert.NotNull(failure.Properties.GetValueOrDefault("JobId"));
        Assert.Equal(typeof(InvalidOperationException).FullName, failure.Properties.GetValueOrDefault("ExceptionType"));
        Assert.Contains("не занято", Assert.IsType<string>(failure.Properties.GetValueOrDefault("ExceptionMessage")));
    }

    /// <summary>
    /// Проверяет, что место, упавшее из-за временного сбоя, получает ночной вопрос в тот же день (ВР17): повтор того же
    /// задания полуночи спрашивает его, а места, уже спрошенные, второй раз не спрашивает.
    /// </summary>
    [Fact]
    public async Task TransientSpotFailureIsRetriedTheSameDay()
    {
        var user = await _host.RegisterAsync("EMP001");
        var brokenOwner = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        var brokenSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        await _host.OccupyAsync(brokenOwner.Id, brokenSpotId);
        await BreakOccupancyAsync(brokenSpotId);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);
        var failed = await _host.ProcessDueMidnightsAsync();
        await _host.ExecuteSqlAsync(
            "UPDATE parking_spot SET occupied_at = @at WHERE id = @id",
            ("at", CoordinationTestHost.StartTime),
            ("id", brokenSpotId));
        _host.SetTime(FirstMidnight.AddMinutes(1));

        var retried = await _host.ProcessDueMidnightsAsync();
        var again = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(0, 0, 1), failed);
        Assert.Equal(new DueRunReport(1, 0, 0), retried);
        Assert.Equal(new DueRunReport(0, 0, 0), again);
        Assert.Equal(SpotStatus.Questioned, (await _host.GetSpotAsync(brokenOwner.Id, brokenSpotId)).Status);
        Assert.Single(await _host.GetNightHistoryAsync(brokenSpotId));
        Assert.Single(await _host.NotificationsOfAsync(brokenOwner.Id));
        Assert.Single(await _host.GetNightHistoryAsync(spotId));
        Assert.Single(await _host.NotificationsOfAsync(user.Id));
    }

    /// <summary>
    /// Проверяет, что навсегда испорченное место не копит задания полуночи (ВР17): повтор того же задания не спрашивает
    /// второй раз места, уже спрошенные; в следующую полночь прошлое задание выполняется вместе с новым и помечается
    /// обработанным, а повторяется только задание последней полуночи.
    /// </summary>
    [Fact]
    public async Task PermanentlyBrokenSpotLeavesOnlyLatestMidnightRetrying()
    {
        var user = await _host.RegisterAsync("EMP001");
        var brokenOwner = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        var brokenSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        await _host.OccupyAsync(brokenOwner.Id, brokenSpotId);
        await BreakOccupancyAsync(brokenSpotId);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight.AddMinutes(1));

        var repeated = await _host.ProcessDueMidnightsAsync();
        var historyAfterRepeat = (await _host.GetNightHistoryAsync(spotId)).Count;
        _host.SetTime(SecondMidnight);
        var next = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(0, 0, 1), repeated);
        Assert.Equal(1, historyAfterRepeat);
        Assert.Equal(new DueRunReport(1, 0, 1), next);
        Assert.Equal(2, (await _host.GetNightHistoryAsync(spotId)).Count);
        Assert.Equal(2, (await _host.NotificationsOfAsync(user.Id)).Count);
        Assert.Equal(4, WithCode(_host, "parking-day.midnight-spot-failed").Length);
        Assert.Equal(
            [SecondMidnight, SecondMidnight.AddDays(1)],
            (await PendingMidnightsAsync(_host)).Select(trigger => trigger.RunAt).Order());
    }

    /// <summary>
    /// Проверяет, что задание полуночи парковки MVP, которое падает при каждом запуске (сбой чтения задания), не
    /// останавливает ночную проверку: следующая полночь всё равно запланирована и выполняется, а упавшее задание
    /// остаётся ожидающим и журналируется.
    /// </summary>
    [Fact]
    public async Task MidnightThatKeepsFailingDoesNotStopNextMidnight()
    {
        FailingSchedulerReads.BrokenTriggers broken = null!;
        await using var host = await CoordinationTestHost.StartAsync(
            database, services => broken = FailingSchedulerReads.Install(services));
        var user = await host.RegisterAsync("EMP001");
        var spotId = await host.AddSpotAsync();
        await host.ProcessDueMidnightsAsync();
        broken.Add(Assert.Single(await PendingMidnightsAsync(host)).Id);
        host.SetTime(FirstMidnight);
        await host.OccupyAsync(user.Id, spotId);

        var failed = await host.ProcessDueMidnightsAsync();
        host.SetTime(SecondMidnight);
        var next = await host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(0, 0, 1), failed);
        Assert.Equal(new DueRunReport(1, 0, 1), next);
        Assert.Equal(SpotStatus.Questioned, (await host.GetSpotAsync(user.Id, spotId)).Status);
        Assert.Single(await host.GetNightHistoryAsync(spotId));
        Assert.Equal(2, WithCode(host, "parking-day.midnight-failed").Length);
        var pending = await PendingMidnightsAsync(host);
        Assert.Equal(
            [FirstMidnight, SecondMidnight.AddDays(1)],
            pending.Select(trigger => trigger.RunAt).Order());
    }

    /// <summary>
    /// Проверяет, что сбой планирования полуночи (парковки MVP из настройки нет в базе) пишется своим событием
    /// <c>parking-day.midnight-schedule-failed</c>, а не выходит исключением, и наступившие задания пачки всё равно
    /// обрабатываются: каждое падает и журналируется само.
    /// </summary>
    [Fact]
    public async Task SchedulingFailureIsLoggedAndDueMidnightsStillRun()
    {
        await using var host = await CoordinationTestHost.StartAsync(
            database,
            settings: new Dictionary<string, string?> { ["Coordination:ParkingId"] = Guid.NewGuid().ToString() });
        await host.AddMidnightTriggerAsync(FirstMidnight);
        host.SetTime(FirstMidnight);

        var report = await host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(0, 0, 1), report);
        var scheduling = Assert.Single(WithCode(host, "parking-day.midnight-schedule-failed"));
        Assert.Equal(LogLevel.Error, scheduling.Level);
        Assert.Equal(
            typeof(InvalidOperationException).FullName, scheduling.Properties.GetValueOrDefault("ExceptionType"));
        Assert.Contains(
            "Coordination:ParkingId",
            Assert.IsType<string>(scheduling.Properties.GetValueOrDefault("ExceptionMessage")));
        Assert.Single(WithCode(host, "parking-day.midnight-failed"));
    }

    /// <summary>
    /// Проверяет, что место, которое нельзя прочитать (статус, которого нет в модели), не останавливает ночную проверку
    /// (ВР17 п.2): полночь ставится и выполняется, остальные места получают ночной вопрос, ничего не падает. Такое место
    /// ломает чтение всей парковки, поэтому ночная проверка читает только парковку без мест и каждое место отдельно.
    /// </summary>
    [Fact]
    public async Task UnreadableSpotDoesNotStopNightCheck()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var spotId = await _host.AddSpotAsync();
        var unreadableSpotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);
        var unknownStatusId = Guid.NewGuid();
        await _host.ExecuteSqlAsync(
            "INSERT INTO spot_state_status (id, name) VALUES (@id, 'Неизвестный')", ("id", unknownStatusId));
        await _host.ExecuteSqlAsync(
            "UPDATE parking_spot SET spot_state_status = @status WHERE id = @id",
            ("status", unknownStatusId),
            ("id", unreadableSpotId));

        var beforeMidnight = await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);
        var atMidnight = await _host.ProcessDueMidnightsAsync();

        Assert.Equal(new DueRunReport(0, 0, 0), beforeMidnight);
        Assert.Equal(new DueRunReport(1, 0, 0), atMidnight);
        await using (var scope = _host.CreateScope())
        {
            var parkings = scope.ServiceProvider.GetRequiredService<IParkingRepository>();
            Assert.Equal(SpotStatus.Questioned, (await parkings.GetParkingSpotByIdAsync(spotId))!.Status);
        }

        Assert.Single(await _host.GetNightHistoryAsync(spotId));
        // Список уведомлений читает всю парковку ради ссылок на места, поэтому вопрос проверяется по доставленному push.
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(NotificationType.NightConfirmationRequested, Assert.Single(_host.PushesTo(user.Id)).Message.Type);
        Assert.Empty(WithCode(_host, "parking-day.midnight-schedule-failed"));
        Assert.Empty(WithCode(_host, "parking-day.midnight-failed"));
        Assert.Empty(WithCode(_host, "parking-day.midnight-spot-failed"));
    }

    /// <summary>Портит занятие места мимо модели: место занято, но момента занятия нет.</summary>
    private Task BreakOccupancyAsync(Guid spotId) =>
        _host.ExecuteSqlAsync("UPDATE parking_spot SET occupied_at = NULL WHERE id = @id", ("id", spotId));

    private static RecordedLogEntry[] WithCode(CoordinationTestHost host, string code) =>
        host.Log.Entries.Where(e => Equals(e.Properties.GetValueOrDefault("EventCode"), code)).ToArray();

    private static async Task<IReadOnlyList<ScheduledTrigger>> PendingMidnightsAsync(CoordinationTestHost host)
    {
        await using var scope = host.CreateScope();
        var triggers = await scope.ServiceProvider.GetRequiredService<ISchedulerRepository>()
            .GetByJobTypeAsync(SchedulerJobType.ParkingMidnight);
        return triggers.Where(trigger => trigger.Status == SchedulerStatus.Pending).ToArray();
    }
}
