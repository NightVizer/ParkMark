using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Tests.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Tests.Offline;

/// <summary>Создаёт офлайн-события и факты о конфликтах для тестов публичными конструкторами и методами моделей.</summary>
internal static class TestOffline
{
    /// <summary>Парковочный день получения событий и регистрации конфликтов в тестах.</summary>
    public static readonly DateOnly Today = new(2026, 12, 7);

    /// <summary>Момент получения события сервером; время задаётся явно, без системных часов.</summary>
    public static readonly DateTimeOffset ReceivedAt = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Момент действия на устройстве без связи.</summary>
    public static readonly DateTimeOffset DeviceAt = new(2026, 12, 7, 9, 30, 0, TimeSpan.Zero);

    /// <summary>Офлайн-событие пользователя над местом без записанного результата синхронизации.</summary>
    public static OccupancyEvent Event(
        Guid userId,
        Guid spotId,
        OccupancyStatus status,
        DateTimeOffset? deviceAt = null) =>
        new(userId, spotId, status, OccupancySource.Offline, Guid.NewGuid(), deviceAt ?? DeviceAt, ReceivedAt);

    /// <summary>Факты о конфликте, зарегистрированном по офлайн-событию пользователя над местом.</summary>
    public static OfflineConflictFacts Conflict(
        Guid userId,
        Guid spotId,
        OccupancyStatus status,
        DateOnly? registeredDay = null,
        bool isOpen = true,
        Guid? parkingId = null,
        DateTimeOffset? deviceAt = null)
    {
        var action = Event(userId, spotId, status, deviceAt);
        action.RecordFirstResult(SyncResult.Conflict, ReceivedAt);
        return new OfflineConflictFacts(
            action,
            parkingId ?? TestSpots.ParkingId,
            Guid.NewGuid(),
            registeredDay ?? Today,
            isOpen);
    }

    /// <summary>Применённое исправление места на парковке тестовых мест.</summary>
    public static AppliedSpotCorrection Correction(Guid spotId, Guid? parkingId = null) =>
        new(parkingId ?? TestSpots.ParkingId, spotId, Guid.NewGuid(), "Место освобождено администратором");
}
