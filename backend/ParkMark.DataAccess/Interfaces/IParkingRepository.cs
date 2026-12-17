using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface IParkingRepository
{
    /// <summary>
    /// Добавляет парковку для сохранения при фиксации транзакции. Метки мест сохраняет фиксация — так же, как у мест,
    /// добавленных к уже сохранённой парковке.
    /// </summary>
    Task AddAsync(Parking parking, CancellationToken ct = default);

    /// <summary>
    /// Блокирует строку парковки до конца текущей транзакции (<c>SELECT … FOR UPDATE</c>): пишущие сценарии одной
    /// парковки идут по очереди (ADR-0002). Вызывается в открытой транзакции; другая транзакция с той же блокировкой
    /// ждёт её фиксации или отката.
    /// </summary>
    Task LockAsync(Guid parkingId, CancellationToken ct = default);

    /// <summary>Загружает парковку со всеми её этажами и местами.</summary>
    Task<Parking?> GetByIdAsync(Guid parkingId, CancellationToken ct = default);

    /// <summary>Возвращает этаж по идентификатору или <see langword="null"/>, если этаж отсутствует.</summary>
    Task<Floor?> GetFloorByIdAsync(Guid floorId, CancellationToken ct = default);

    /// <summary>Возвращает парковочное место по идентификатору или <see langword="null"/>, если место отсутствует.</summary>
    Task<ParkingSpot?> GetParkingSpotByIdAsync(Guid spotId, CancellationToken ct = default);
}
