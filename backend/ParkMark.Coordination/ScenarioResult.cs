namespace ParkMark.Coordination;

/// <summary>Исход сценария: успех или отказ с кодом.</summary>
public enum ScenarioOutcome
{
    /// <summary>Сценарий выполнен.</summary>
    Succeeded,

    /// <summary>Сценарий отказал с кодом из <see cref="CoordinationErrorCodes"/>.</summary>
    Denied
}

/// <summary>Отказ сценария.</summary>
/// <param name="Code">Код отказа из <see cref="CoordinationErrorCodes"/>.</param>
/// <param name="AlternativeAddress">Запасная парковка — только у <see cref="CoordinationErrorCodes.NoSpots"/>.</param>
/// <param name="Field">
/// Поле тела или параметр запроса, к которому относится отказ, — имя в контракте (camelCase); только у
/// <see cref="CoordinationErrorCodes.ValidationFailed"/>, когда сценарий может его назвать.
/// </param>
public sealed record ScenarioError(string Code, string? AlternativeAddress = null, string? Field = null);

/// <summary>Общее у результатов сценария с данными и без: по ним исполнитель решает, фиксировать ли транзакцию.</summary>
internal interface IScenarioResult
{
    /// <summary>Исход сценария.</summary>
    ScenarioOutcome Outcome { get; }

    /// <summary>Отказ или <see langword="null"/> при успехе.</summary>
    ScenarioError? Error { get; }
}

/// <summary>Результат сценария без данных.</summary>
public sealed record ScenarioResult : IScenarioResult
{
    private ScenarioResult(ScenarioOutcome outcome, ScenarioError? error)
    {
        Outcome = outcome;
        Error = error;
    }

    /// <summary>Исход сценария.</summary>
    public ScenarioOutcome Outcome { get; }

    /// <summary>Отказ или <see langword="null"/> при успехе.</summary>
    public ScenarioError? Error { get; }

    /// <summary>Успех.</summary>
    public static ScenarioResult Ok() => new(ScenarioOutcome.Succeeded, null);

    /// <summary>Отказ с кодом.</summary>
    public static ScenarioResult Fail(string code) => Fail(new ScenarioError(code));

    /// <summary>Отказ.</summary>
    public static ScenarioResult Fail(ScenarioError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(ScenarioOutcome.Denied, error);
    }
}

/// <summary>Результат сценария с данными при успехе.</summary>
public sealed record ScenarioResult<T> : IScenarioResult
{
    private ScenarioResult(ScenarioOutcome outcome, T? data, ScenarioError? error)
    {
        Outcome = outcome;
        Data = data;
        Error = error;
    }

    /// <summary>Исход сценария.</summary>
    public ScenarioOutcome Outcome { get; }

    /// <summary>Данные успеха или <see langword="default"/> при отказе.</summary>
    public T? Data { get; }

    /// <summary>Отказ или <see langword="null"/> при успехе.</summary>
    public ScenarioError? Error { get; }

    /// <summary>Успех с данными.</summary>
    public static ScenarioResult<T> Ok(T data) => new(ScenarioOutcome.Succeeded, data, null);

    /// <summary>Отказ с кодом.</summary>
    public static ScenarioResult<T> Fail(string code) => Fail(new ScenarioError(code));

    /// <summary>Отказ.</summary>
    public static ScenarioResult<T> Fail(ScenarioError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(ScenarioOutcome.Denied, default, error);
    }
}
