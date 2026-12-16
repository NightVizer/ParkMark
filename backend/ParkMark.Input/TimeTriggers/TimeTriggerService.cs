using Microsoft.Extensions.Options;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.TimeTriggers;

/// <summary>
/// Цикл «Запуска по времени»: каждые <see cref="TimeTriggerOptions.Interval"/> по часам <see cref="TimeProvider"/>
/// вызывает задания по очереди. Каждое задание получает свою область DI и область журнала
/// <c>time-trigger.&lt;имя&gt;</c>. Сбой задания журналируется, остальные задания и следующие проходы идут дальше.
/// </summary>
internal sealed class TimeTriggerService(
    IEnumerable<ITimeTriggerJob> jobs,
    IServiceScopeFactory scopes,
    TimeProvider time,
    IOptions<TimeTriggerOptions> options,
    ILogContextScopeFactory logScopes,
    IAppLogger<TimeTriggerService> logger) : BackgroundService
{
    private readonly ITimeTriggerJob[] _jobs = jobs.ToArray();
    private PeriodicTimer? _timer;

    /// <summary>
    /// Таймер создаётся до окончания старта приложения: сдвиг часов сразу после старта не теряется, даже если
    /// <see cref="ExecuteAsync"/> ещё не начал ждать.
    /// </summary>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (settings.Enabled)
            _timer = new PeriodicTimer(settings.Interval, time);
        return base.StartAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        _timer?.Dispose();
        base.Dispose();
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_timer is not { } timer)
        {
            logger.Log(LogSeverity.Info, new LogEntry("time-trigger.disabled", "«Запуск по времени» выключен"));
            return;
        }

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                foreach (var job in _jobs)
                    await RunJobAsync(job, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunJobAsync(ITimeTriggerJob job, CancellationToken ct)
    {
        using var logScope = logScopes.Begin(operation: $"time-trigger.{job.Name}");
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var report = await job.RunAsync(scope.ServiceProvider, ct);
            var idle = report is { Handled: 0, Skipped: 0, Failed: 0 };
            logger.Log(idle ? LogSeverity.Debug : LogSeverity.Info, new LogEntry(
                "time-trigger.completed",
                "Задание {Job}: выполнено {Handled}, пропущено {Skipped}, с ошибкой {Failed}",
                ("Job", job.Name),
                ("Handled", report.Handled),
                ("Skipped", report.Skipped),
                ("Failed", report.Failed)));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            logger.Log(
                LogSeverity.Error,
                new LogEntry(
                    "time-trigger.failed",
                    "Задание {Job} упало: {ExceptionType}",
                    ("Job", job.Name),
                    ("ExceptionType", error.GetType().FullName)),
                error);
        }
    }
}
