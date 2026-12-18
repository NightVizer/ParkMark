namespace ParkMark.DataAccess;

/// <summary>Смена закрытия места по записи истории действия администратора: закрытие или открытие.</summary>
/// <param name="HistoryId">Запись истории.</param>
/// <param name="SpotId">Место.</param>
/// <param name="At">Время записи.</param>
/// <param name="IsActive">Активно ли место после записи: <see langword="false"/> — закрыто, <see langword="true"/> — открыто.</param>
public sealed record SpotAvailabilityChange(
    Guid HistoryId,
    Guid SpotId,
    DateTimeOffset At,
    bool IsActive);
