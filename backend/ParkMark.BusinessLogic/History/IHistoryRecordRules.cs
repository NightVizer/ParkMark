namespace ParkMark.BusinessLogic.History;

/// <summary>
/// Внешний контракт записи события в историю. Повтор по ключу события координация отсекает до вызова;
/// уникальность записи обеспечивает БД.
/// </summary>
public interface IHistoryRecordRules
{
    /// <summary>Решает, значимо ли событие и согласованы ли его типизированные детали.</summary>
    HistoryRecordDecision Record(HistoryFacts facts);
}
