using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Offline;

/// <summary>
/// Факты о зарегистрированном офлайн-конфликте. Открытость выводится из истории; <see cref="RegisteredDay"/> —
/// парковочный день регистрации конфликта на сервере в часовом поясе парковки.
/// </summary>
public sealed class OfflineConflictFacts
{
    /// <summary>Создаёт факты о конфликте.</summary>
    /// <param name="action">Исходное офлайн-событие с первым результатом синхронизации «конфликт».</param>
    /// <param name="parkingId">Парковка места события.</param>
    /// <param name="conflictHistoryId">Запись истории о регистрации конфликта.</param>
    /// <param name="registeredDay">Парковочный день регистрации конфликта.</param>
    /// <param name="isOpen">Конфликт ещё не разрешён.</param>
    public OfflineConflictFacts(
        OccupancyEvent action,
        Guid parkingId,
        Guid conflictHistoryId,
        DateOnly registeredDay,
        bool isOpen)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!action.HasSource(OccupancySource.Offline))
            throw new ArgumentException("Конфликт возникает только у офлайн-события.", nameof(action));
        if (action.SyncResult != SyncResult.Conflict)
            throw new ArgumentException("Первый результат события конфликта — «конфликт».", nameof(action));
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(parkingId));
        if (conflictHistoryId == Guid.Empty)
            throw new ArgumentException("Нужна запись истории о конфликте.", nameof(conflictHistoryId));

        Action = action;
        ParkingId = parkingId;
        ConflictHistoryId = conflictHistoryId;
        RegisteredDay = registeredDay;
        IsOpen = isOpen;
    }

    /// <summary>Исходное офлайн-событие с первым результатом синхронизации; правила его только читают.</summary>
    public OccupancyEvent Action { get; }

    /// <summary>Парковка места события.</summary>
    public Guid ParkingId { get; }

    /// <summary>Запись истории о регистрации конфликта.</summary>
    public Guid ConflictHistoryId { get; }

    /// <summary>Парковочный день регистрации конфликта на сервере.</summary>
    public DateOnly RegisteredDay { get; }

    /// <summary>Конфликт ещё не разрешён.</summary>
    public bool IsOpen { get; }
}
