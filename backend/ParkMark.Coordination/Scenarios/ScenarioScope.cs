namespace ParkMark.Coordination.Scenarios;

/// <summary>Состояние одного прохода сценария; создаёт <see cref="ScenarioRunner"/>.</summary>
internal sealed class ScenarioScope(string operation)
{
    /// <summary>Код операции сценария.</summary>
    public string Operation { get; } = operation;
}
