using Microsoft.Extensions.Options;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Выполняет пишущий сценарий в одной транзакции: успех фиксируется, отказ откатывается, исключение откатывает
/// транзакцию и пробрасывается. Отказ, помеченный <see cref="ScenarioScope.KeepOnDenial"/>, фиксируется. Если БД
/// отклонила фиксацию, сценарий выполняется заново на свежих данных.
/// </summary>
internal sealed class ScenarioRunner(
    IUnitOfWork unitOfWork,
    ILogContextScopeFactory logScopes,
    TimeProvider time,
    IOptions<CoordinationOptions> options,
    IAppLogger<ScenarioRunner> log)
{
    /// <summary>Выполняет сценарий с данными.</summary>
    public Task<ScenarioResult<T>> RunAsync<T>(
        string operation,
        Func<ScenarioScope, CancellationToken, Task<ScenarioResult<T>>> body,
        CancellationToken ct) =>
        RunCoreAsync(operation, body, ct);

    /// <summary>Выполняет сценарий без данных.</summary>
    public Task<ScenarioResult> RunAsync(
        string operation,
        Func<ScenarioScope, CancellationToken, Task<ScenarioResult>> body,
        CancellationToken ct) =>
        RunCoreAsync(operation, body, ct);

    private async Task<TResult> RunCoreAsync<TResult>(
        string operation,
        Func<ScenarioScope, CancellationToken, Task<TResult>> body,
        CancellationToken ct)
        where TResult : IScenarioResult
    {
        using var logScope = logScopes.Begin(operation: operation);
        var now = time.GetUtcNow();
        var attempts = Math.Max(1, options.Value.CommitAttempts);
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            var scope = new ScenarioScope(operation, now);
            await unitOfWork.BeginAsync(ct);
            TResult result;
            try
            {
                result = await body(scope, ct);
            }
            catch
            {
                await unitOfWork.RollbackAsync(CancellationToken.None);
                throw;
            }

            if (result.Outcome == ScenarioOutcome.Denied && !scope.KeepsOnDenial)
            {
                await unitOfWork.RollbackAsync(ct);
                LogFinished(result, attempt);
                return result;
            }

            if (await unitOfWork.CommitAsync(ct) == CommitResult.Succeeded)
            {
                LogFinished(result, attempt);
                return result;
            }
        }

        throw new InvalidOperationException(
            $"Сценарий {operation} не зафиксирован за {attempts} попытки: БД отклоняла фиксацию.");
    }

    private void LogFinished(IScenarioResult result, int attempt) =>
        log.Log(LogSeverity.Info, new LogEntry(
            "scenario.finished",
            "Сценарий завершён: {Outcome} {ErrorCode}, попытка {Attempt}",
            ("Outcome", result.Outcome.ToString()),
            ("ErrorCode", result.Error?.Code),
            ("Attempt", attempt)));
}
