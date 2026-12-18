using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.ParkingActions;

/// <summary>
/// Реализует <see cref="IParkingDayCoordinator"/>. Сначала своей транзакцией ставит задание на ближайшую полночь, если
/// его нет; сбой планирования журналируется и пачку не прерывает. Затем обрабатывает наступившие задания полуночи
/// парковки MVP по одному. Полночь — несколько транзакций, каждая под блокировкой парковки (ADR 0002): начало
/// перечитывает задание и выбирает места для вопроса; каждое место проверяется своей транзакцией, и
/// упавшее место журналируется, не откатывая остальные; конец помечает задание обработанным. Полночь с упавшим местом
/// не выполнена (ВР17): задание остаётся ожидающим и повторяется с задержкой, а повтор спрашивает только упавшие места.
/// Если наступило другое задание полуночи, упавшие места повторяет оно, а это задание помечается обработанным. Проверяется последняя
/// наступившая полночь, а следующее задание ставится на ближайшую полночь после текущего момента, поэтому после простоя
/// выполняется одна пропущенная полночь — последняя.
/// </summary>
internal sealed class ParkingDayCoordinator(
    ScenarioRunner runner,
    ParkingSnapshotReader snapshots,
    ISchedulerRepository scheduler,
    INightCheckRules night,
    ISpotChangeCoordinator spotChanges,
    ParkingCalendar calendar,
    DueTriggerBatch dueBatch,
    IAppLogger<ParkingDayCoordinator> log) : IParkingDayCoordinator
{
    /// <inheritdoc />
    public async Task<DueRunReport> ProcessDueMidnightsAsync(CancellationToken ct)
    {
        await TryScheduleNextMidnightAsync(ct);
        return await dueBatch.RunAsync(
            SchedulerJobType.ParkingMidnight,
            (triggerId, _, token) => ProcessMidnightAsync(triggerId, token),
            new DueFailureLog(
                "parking-day.midnight-failed",
                "Полночь парковки не обработана; задание остаётся ожидающим и повторится позже"),
            ct);
    }

    /// <summary>
    /// Своя транзакция: если у парковки MVP нет ожидающего задания на ближайшую полночь, ставит его. Так первое задание
    /// появляется без отдельного вызова при старте, а следующее — даже если текущая полночь падает при каждом запуске
    /// (Р1 п.2). Сбой журналируется событием <c>parking-day.midnight-schedule-failed</c> и пачку не прерывает.
    /// </summary>
    private async Task TryScheduleNextMidnightAsync(CancellationToken ct)
    {
        try
        {
            await runner.RunAsync("parking-day.ensure-midnight", async (scope, token) =>
            {
                var snapshot = await snapshots.ReadForChangeAsync(token);
                await ScheduleNextAsync(snapshot.Parking, scope.Now, token);
                return ScenarioResult.Ok();
            }, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.Log(LogSeverity.Error, new LogEntry(
                "parking-day.midnight-schedule-failed",
                "Следующая полночь парковки не запланирована; планирование повторится при следующем запуске"), e);
        }
    }

    /// <summary>
    /// Одна полночь: начало, проверка каждого выбранного места своей транзакцией и конец. Если место упало, полночь
    /// не выполнена: исключение отдаёт задание пачке, она журналирует его и откладывает повтор. Повтор той же полуночи
    /// ничего не меняет у мест, уже спрошенных: правило ночной проверки не спрашивает место второй раз за ту же
    /// полночь.
    /// </summary>
    private async Task<DueItemOutcome> ProcessMidnightAsync(Guid triggerId, CancellationToken ct)
    {
        var started = await runner.RunAsync<MidnightRun?>("parking-day.midnight", async (scope, token) =>
        {
            var trigger = await scheduler.GetByIdAsync(triggerId, token);
            if (trigger is null || !trigger.IsDue(scope.Now))
                return ScenarioResult<MidnightRun?>.Ok(null);

            var snapshot = await snapshots.ReadForChangeAsync(token);
            var parking = snapshot.Parking;
            if (trigger.TargetId != parking.Id)
                throw new InvalidOperationException(
                    $"Задание полуночи {trigger.Id} относится к парковке {trigger.TargetId}, а не к парковке MVP.");

            // Последняя наступившая полночь — начало текущего парковочного дня. После простоя это не срок задания, а
            // полночь сегодняшнего дня: так спрашиваются и занятия, начатые во время простоя.
            var day = calendar.LocalDay(parking, scope.Now);
            var midnightUtc = calendar.MidnightUtc(parking, day.AddDays(-1));
            var spotIds = snapshot.Spots
                .Where(spot => ShouldCheck(snapshot, spot, day, midnightUtc))
                .Select(spot => spot.Id)
                .ToArray();
            return ScenarioResult<MidnightRun?>.Ok(new MidnightRun(day, midnightUtc, spotIds));
        }, ct);
        if (started.Data is not { } run)
            return DueItemOutcome.Skipped;

        var failedSpots = 0;
        foreach (var spotId in run.SpotIds)
        {
            if (!await CheckSpotAsync(spotId, run, ct))
                failedSpots++;
        }

        var finished = await runner.RunAsync<bool>("parking-day.midnight-finish", async (scope, token) =>
        {
            var trigger = await scheduler.GetByIdAsync(triggerId, token);
            if (trigger is null)
                return ScenarioResult<bool>.Ok(true);
            if (failedSpots > 0 && !await AnotherMidnightDueAsync(trigger, scope.Now, token))
                return ScenarioResult<bool>.Ok(false);

            trigger.MarkHandled();
            return ScenarioResult<bool>.Ok(true);
        }, ct);
        if (!finished.Data)
            throw new InvalidOperationException(
                $"Ночная проверка не выполнена для мест: {failedSpots}; полночь повторится для них.");

        return DueItemOutcome.Handled;
    }

    /// <summary>
    /// Отбор мест для проверки: место, которое правило спросило бы сейчас. Место, на котором правило падает, тоже
    /// отбирается: его ошибка журналируется в его собственной транзакции, а не обрывает полночь.
    /// </summary>
    private bool ShouldCheck(ParkingSnapshot snapshot, ParkingSpot spot, DateOnly day, DateTimeOffset midnightUtc)
    {
        try
        {
            return night.OpenNightCheck(snapshot.Facts(spot), day, midnightUtc).Outcome != NightOccupancyOutcome.NoChange;
        }
        catch (Exception)
        {
            return true;
        }
    }

    /// <summary>
    /// Ночная проверка одного места своей транзакцией под блокировкой парковки: место перечитывается, решение
    /// принимается заново. Сбой журналируется событием <c>parking-day.midnight-spot-failed</c> и не мешает остальным.
    /// Возвращает, проверено ли место.
    /// </summary>
    private async Task<bool> CheckSpotAsync(Guid spotId, MidnightRun run, CancellationToken ct)
    {
        try
        {
            await runner.RunAsync("parking-day.midnight-spot", async (scope, token) =>
            {
                var snapshot = await snapshots.ReadForChangeAsync(token);
                if (snapshot.FindSpot(spotId) is not { } spot)
                    return ScenarioResult.Ok();

                var decision = night.OpenNightCheck(snapshot.Facts(spot), run.Day, run.MidnightUtc);
                switch (decision.Outcome)
                {
                    case NightOccupancyOutcome.MarkAndAsk:
                        await spotChanges.ApplyNightAsync(scope, snapshot, decision, token);
                        break;
                    case NightOccupancyOutcome.NoChange:
                        break;
                    default:
                        throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у ночной проверки.");
                }

                return ScenarioResult.Ok();
            }, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.Log(LogSeverity.Error, new LogEntry(
                "parking-day.midnight-spot-failed",
                "Ночная проверка места {SpotId} не выполнена; остальные места проверяются",
                ("SpotId", spotId)), e);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Есть ли у парковки другое ожидающее задание полуночи, срок которого наступил: тогда места, упавшие у
    /// <paramref name="trigger"/>, повторит оно, и задания полуночи при навсегда испорченном месте не копятся.
    /// </summary>
    private async Task<bool> AnotherMidnightDueAsync(ScheduledTrigger trigger, DateTimeOffset now, CancellationToken ct)
    {
        var triggers = await scheduler.GetByJobTypeAsync(SchedulerJobType.ParkingMidnight, ct);
        return triggers.Any(other =>
            other.Id != trigger.Id
            && other.Status == SchedulerStatus.Pending
            && other.TargetId == trigger.TargetId
            && other.RunAt <= now);
    }

    /// <summary>
    /// Ставит задание на ближайшую полночь после <paramref name="now"/>, если ожидающего задания на неё или позже у
    /// парковки ещё нет. Ожидающее задание прошлой полуночи, которое падает, не мешает поставить следующее.
    /// </summary>
    private async Task ScheduleNextAsync(Parking parking, DateTimeOffset now, CancellationToken ct)
    {
        var next = calendar.NextMidnightUtc(parking, now);
        var triggers = await scheduler.GetByJobTypeAsync(SchedulerJobType.ParkingMidnight, ct);
        if (!triggers.Any(trigger =>
                trigger.Status == SchedulerStatus.Pending && trigger.TargetId == parking.Id && trigger.RunAt >= next))
            await scheduler.AddAsync(ScheduledTrigger.ForParkingMidnight(parking.Id, next), ct);
    }

    /// <summary>Полночь, начатая заданием: парковочный день, момент полуночи и места для проверки.</summary>
    private sealed record MidnightRun(DateOnly Day, DateTimeOffset MidnightUtc, IReadOnlyList<Guid> SpotIds);
}
