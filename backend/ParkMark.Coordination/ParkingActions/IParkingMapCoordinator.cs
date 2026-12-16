namespace ParkMark.Coordination.ParkingActions;

/// <summary>Карта парковки: только чтение, без транзакции и блокировки.</summary>
public interface IParkingMapCoordinator
{
    /// <summary>
    /// Возвращает карту глазами пользователя: этажи и места, что подходит ему и что его, его вместимость N.
    /// Занимающих видит только администратор. Пользователя нет — <see cref="CoordinationErrorCodes.Unauthenticated"/>.
    /// </summary>
    Task<ScenarioResult<ParkingMapView>> GetMapAsync(Guid userId, CancellationToken ct);
}
