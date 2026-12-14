using Microsoft.Extensions.Options;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Выполняет пишущий сценарий в одной транзакции: успех фиксируется, отказ откатывается, исключение откатывает
/// транзакцию и пробрасывается. Если БД отклонила фиксацию, сценарий выполняется заново на свежих данных.
/// </summary>
internal sealed class ScenarioRunner(
    IUnitOfWork unitOfWork,
    ILogContextScopeFactory logScopes,
    IOptions<CoordinationOptions> options,
    IAppLogger<ScenarioRunner> log)
{
    /// <summary>Выполняет сценарий с данными.</summary>
    public async Task<ScenarioResult<T>> RunAsync<T>(
        string operation,
        Func<ScenarioScope, CancellationToken, Task<ScenarioResult<T>>> body,
        CancellationToken ct)
    {
        using var logScope = logScopes.Begin(operation: operation);
        var attempts = Math.Max(1, options.Value.CommitAttempts);
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            await unitOfWork.BeginAsync(ct);
            ScenarioResult<T> result;
            try
            {
                result = await body(new ScenarioScope(operation), ct);
            }
            catch
            {
                await unitOfWork.RollbackAsync(CancellationToken.None);
                throw;
            }

            if (result.Outcome == ScenarioOutcome.Denied)
            {
                await unitOfWork.RollbackAsync(ct);
                LogFinished(result.Outcome, result.Error, attempt);
                return result;
            }

            if (await unitOfWork.CommitAsync(ct) == CommitResult.Succeeded)
            {
                LogFinished(result.Outcome, result.Error, attempt);
                return result;
            }
        }

        throw new InvalidOperationException(
            $"Сценарий {operation} не зафиксирован за {attempts} попытки: БД отклоняла фиксацию.");
    }

    private void LogFinished(ScenarioOutcome outcome, ScenarioError? error, int attempt) =>
        log.Log(LogSeverity.Info, new LogEntry(
            "scenario.finished",
            "Сценарий завершён: {Outcome} {ErrorCode}, попытка {Attempt}",
            ("Outcome", outcome.ToString()),
            ("ErrorCode", error?.Code),
            ("Attempt", attempt)));
}
