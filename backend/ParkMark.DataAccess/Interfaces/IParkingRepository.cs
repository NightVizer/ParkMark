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

    /// <summary>
    /// Загружает парковку без этажей и мест и без отслеживания: только её собственные поля (название, часовой пояс).
    /// Испорченное место парковки такое чтение не ломает. Изменения такой парковки не сохраняются.
    /// </summary>
    Task<Parking?> GetWithoutSpotsAsync(Guid parkingId, CancellationToken ct = default);

    /// <summary>
    /// Идентификаторы мест парковки, которые заняты или «под вопросом». Сами места не загружаются, поэтому место,
    /// которое нельзя прочитать, остальным не мешает; место со статусом, которого нет в модели, в список не попадает.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetOccupiedSpotIdsAsync(Guid parkingId, CancellationToken ct = default);

    /// <summary>Загружает парковку со всеми её этажами и местами.</summary>
    Task<Parking?> GetByIdAsync(Guid parkingId, CancellationToken ct = default);

    /// <summary>Возвращает этаж по идентификатору или <see langword="null"/>, если этаж отсутствует.</summary>
    Task<Floor?> GetFloorByIdAsync(Guid floorId, CancellationToken ct = default);

    /// <summary>Возвращает парковочное место по идентификатору или <see langword="null"/>, если место отсутствует.</summary>
    Task<ParkingSpot?> GetParkingSpotByIdAsync(Guid spotId, CancellationToken ct = default);
}
