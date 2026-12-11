namespace ParkMark.BusinessLogic.History;

/// <summary>Исход решения о записи события в историю.</summary>
public enum HistoryRecordOutcome
{
    /// <summary>Событие значимо и детали согласованы; координация сохраняет переданные факты.</summary>
    Record,

    /// <summary>Событие не значимо для истории. Сейчас значимы все действия, исход оставлен на будущее.</summary>
    Skip,

    /// <summary>Детали не согласованы; запись не сохраняется.</summary>
    InvalidFacts
}

/// <summary>
/// Решение о записи события в историю. Парковка задана для всех исходов;
/// идентификатор записи — только для <see cref="HistoryRecordOutcome.Record"/>.
/// </summary>
public sealed class HistoryRecordDecision
{
    private HistoryRecordDecision(HistoryRecordOutcome outcome, Guid? entryId, Guid parkingId)
    {
        Outcome = outcome;
        EntryId = entryId;
        ParkingId = parkingId;
    }

    /// <summary>Исход решения.</summary>
    public HistoryRecordOutcome Outcome { get; }

    /// <summary>Идентификатор сохраняемой записи; задан только для <see cref="HistoryRecordOutcome.Record"/>.</summary>
    public Guid? EntryId { get; }

    /// <summary>Парковка события, в том числе для отказа без брони.</summary>
    public Guid ParkingId { get; }

    /// <summary>Записать событие с указанным идентификатором.</summary>
    public static HistoryRecordDecision Record(Guid entryId, Guid parkingId) =>
        new(HistoryRecordOutcome.Record, entryId, parkingId);

    /// <summary>Событие не значимо.</summary>
    public static HistoryRecordDecision Skip(Guid parkingId) =>
        new(HistoryRecordOutcome.Skip, null, parkingId);

    /// <summary>Детали события не согласованы.</summary>
    public static HistoryRecordDecision InvalidFacts(Guid parkingId) =>
        new(HistoryRecordOutcome.InvalidFacts, null, parkingId);
}
