namespace ParkMark.Coordination.Scenarios;

/// <summary>Состояние одного прохода сценария; создаёт <see cref="ScenarioRunner"/>.</summary>
internal sealed class ScenarioScope(string operation, DateTimeOffset now)
{
    /// <summary>Код операции сценария.</summary>
    public string Operation { get; } = operation;

    /// <summary>Одно время на все записи сценария, взятое из управляемых часов.</summary>
    public DateTimeOffset Now { get; } = now;

    /// <summary>Отказ сценария фиксируется, а не откатывается: см. <see cref="KeepOnDenial"/>.</summary>
    public bool KeepsOnDenial { get; private set; }

    /// <summary>
    /// Помечает отказ, исход которого правила требуют сохранить, например отзыв всех токенов при повторе заменённого
    /// refresh-токена: исполнитель фиксирует транзакцию и возвращает отказ.
    /// </summary>
    public void KeepOnDenial() => KeepsOnDenial = true;
}
