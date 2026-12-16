using Microsoft.Extensions.Options;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Что журналировать, когда задание пачки не выполнено.</summary>
/// <param name="EventCode">Код события журнала.</param>
/// <param name="Message">Сообщение журнала.</param>
internal sealed record DueFailureLog(string EventCode, string Message);

/// <summary>
/// Пачка наступивших заданий «Запуска по времени» одного вида: не больше <c>DueBatchSize</c> заданий, каждое — своим
/// вызовом в своей области журнала с идентификатором задания. Ошибка задания журналируется, а задание остаётся
/// ожидающим и откладывается (<see cref="Models.Entity.ScheduledTrigger.RecordFailure"/>): задания, которые падают при
/// каждом запуске, не занимают каждую пачку и не мешают остальным.
/// </summary>
internal sealed class DueTriggerBatch(
    ScenarioRunner runner,
    ISchedulerRepository scheduler,
    TimeProvider time,
    ILogContextScopeFactory logScopes,
    IOptions<CoordinationOptions> options,
    IAppLogger<DueTriggerBatch> log)
{
    /// <summary>
    /// Выполняет наступившие задания вида <paramref name="jobType"/> по одному через <paramref name="process"/>,
    /// который получает идентификатор задания и цели.
    /// </summary>
    public async Task<DueRunReport> RunAsync(
        SchedulerJobType jobType,
        Func<Guid, Guid, CancellationToken, Task<DueItemOutcome>> process,
        DueFailureLog failure,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(failure);

        var due = await scheduler.GetDueAsync(jobType, time.GetUtcNow(), Math.Max(1, options.Value.DueBatchSize), ct);
        int handled = 0, skipped = 0, failed = 0;
        foreach (var trigger in due)
        {
            using var logScope = logScopes.Begin(jobId: trigger.Id.ToString());
            try
            {
                if (await process(trigger.Id, trigger.TargetId, ct) == DueItemOutcome.Handled)
                    handled++;
                else
                    skipped++;
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                failed++;
                log.Log(LogSeverity.Error, new LogEntry(failure.EventCode, failure.Message), e);
                await RecordFailureAsync(trigger.Id, ct);
            }
        }

        return new DueRunReport(handled, skipped, failed);
    }

    /// <summary>Своя транзакция: задание перечитывается и откладывается. Сбой записи журналируется и пачку не прерывает.</summary>
    private async Task RecordFailureAsync(Guid triggerId, CancellationToken ct)
    {
        try
        {
            await runner.RunAsync("scheduler.record-failure", async (scope, token) =>
            {
                var trigger = await scheduler.GetByIdAsync(triggerId, token);
                trigger?.RecordFailure(scope.Now);
                return ScenarioResult.Ok();
            }, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.Log(LogSeverity.Error, new LogEntry(
                "scheduler.failure-not-recorded",
                "Ошибка задания не записана; задание повторится при следующем запуске"), e);
        }
    }
}
