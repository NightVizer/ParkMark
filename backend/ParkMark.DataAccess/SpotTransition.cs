using ParkMark.Models;

namespace ParkMark.DataAccess;

/// <summary>Переход места по записи истории о месте: статусы до и после в момент записи.</summary>
/// <param name="HistoryId">Запись истории.</param>
/// <param name="SpotId">Место.</param>
/// <param name="At">Время записи.</param>
/// <param name="PreviousStatus">Статус места до.</param>
/// <param name="NewStatus">Статус места после.</param>
public sealed record SpotTransition(
    Guid HistoryId,
    Guid SpotId,
    DateTimeOffset At,
    SpotStatus PreviousStatus,
    SpotStatus NewStatus);
