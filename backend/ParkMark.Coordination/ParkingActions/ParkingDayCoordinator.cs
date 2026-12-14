using Microsoft.Extensions.Options;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.ParkingActions;

/// <summary>
/// Реализует <see cref="IParkingDayCoordinator"/>. Сначала своей транзакцией ставит задание полуночи, если ожидающего
/// нет; затем обрабатывает наступившие задания полуночи парковки MVP по одному, каждое в своей транзакции под
/// блокировкой парковки. Полночь задания — его срок; следующее задание ставится на ближайшую полночь после текущего
/// момента, поэтому после простоя выполняется одна пропущенная полночь.
/// </summary>
internal sealed class ParkingDayCoordinator(
    ScenarioRunner runner,
    ParkingSnapshotReader snapshots,
    ISchedulerRepository scheduler,
    INightCheckRules night,
    ISpotChangeCoordinator spotChanges,
    ParkingCalendar calendar,
    TimeProvider time,
    ILogContextScopeFactory logScopes,
    IOptions<CoordinationOptions> options,
    IAppLogger<ParkingDayCoordinator> log) : IParkingDayCoordinator
{
    /// <inheritdoc />
    public async Task<DueRunReport> ProcessDueMidnightsAsync(CancellationToken ct)
    {
        await EnsureMidnightScheduledAsync(ct);

        var due = await scheduler.GetDueAsync(SchedulerJobType.ParkingMidnight, time.GetUtcNow(), ct);
        int handled = 0, skipped = 0, failed = 0;
        foreach (var trigger in due.OrderBy(trigger => trigger.RunAt).Take(Math.Max(1, options.Value.DueBatchSize)))
        {
            using var logScope = logScopes.Begin(jobId: trigger.Id.ToString());
            try
            {
                var outcome = await ProcessMidnightAsync(trigger.Id, ct);
                if (outcome == DueItemOutcome.Handled)
                    handled++;
                else
                    skipped++;
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                failed++;
                log.Log(LogSeverity.Error, new LogEntry(
                    "parking-day.midnight-failed",
                    "Полночь парковки не обработана; задание остаётся ожидающим и повторится"), e);
            }
        }

        return new DueRunReport(handled, skipped, failed);
    }

    /// <summary>
    /// Своя транзакция: если у парковки MVP нет ожидающего задания полуночи, ставит его на ближайшую полночь. Так первое
    /// задание появляется без отдельного вызова при старте.
    /// </summary>
    private Task EnsureMidnightScheduledAsync(CancellationToken ct) =>
        runner.RunAsync("parking-day.ensure-midnight", async (scope, token) =>
        {
            var snapshot = await snapshots.ReadForChangeAsync(token);
            var parkingId = snapshot.Parking.Id;
            var triggers = await scheduler.GetByJobTypeAsync(SchedulerJobType.ParkingMidnight, token);
            if (!triggers.Any(trigger => trigger.Status == SchedulerStatus.Pending && trigger.TargetId == parkingId))
                await ScheduleNextAsync(snapshot.Parking, scope.Now, token);
            return ScenarioResult.Ok();
        }, ct);

    /// <summary>
    /// Одна полночь в своей транзакции: задание перечитывается под блокировкой парковки, каждое занятое место
    /// проверяется правилом ночной проверки на полночь задания, задание помечается обработанным, следующее ставится на
    /// ближайшую полночь после текущего момента.
    /// </summary>
    private async Task<DueItemOutcome> ProcessMidnightAsync(Guid triggerId, CancellationToken ct)
    {
        var result = await runner.RunAsync<DueItemOutcome>("parking-day.midnight", async (scope, token) =>
        {
            var trigger = await scheduler.GetByIdAsync(triggerId, token);
            if (trigger is null || !trigger.IsDue(scope.Now))
                return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Skipped);

            var snapshot = await snapshots.ReadForChangeAsync(token);
            var parking = snapshot.Parking;
            if (trigger.TargetId != parking.Id)
                throw new InvalidOperationException(
                    $"Задание полуночи {trigger.Id} относится к парковке {trigger.TargetId}, а не к парковке MVP.");

            // Срок задания — полночь, которой начинается парковочный день; полночь берётся из календаря по этому дню.
            var day = calendar.LocalDay(parking, trigger.RunAt);
            var midnightUtc = calendar.MidnightUtc(parking, day.AddDays(-1));
            foreach (var spot in snapshot.Spots)
            {
                var decision = night.OpenNightCheck(snapshot.Facts(spot), day, midnightUtc);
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
            }

            trigger.MarkHandled();
            await ScheduleNextAsync(parking, scope.Now, token);
            return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Handled);
        }, ct);
        return result.Data;
    }

    private Task ScheduleNextAsync(Parking parking, DateTimeOffset now, CancellationToken ct) =>
        scheduler.AddAsync(ScheduledTrigger.ForParkingMidnight(parking.Id, calendar.NextMidnightUtc(parking, now)), ct);
}
