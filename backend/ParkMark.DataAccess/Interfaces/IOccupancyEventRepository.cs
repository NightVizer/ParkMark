using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface IOccupancyEventRepository
{
    /// <summary>Добавляет событие занятия или освобождения места для сохранения при фиксации транзакции.</summary>
    Task AddAsync(OccupancyEvent occupancyEvent, CancellationToken ct = default);

    /// <summary>Возвращает событие по серверному идентификатору или <see langword="null"/>, если оно отсутствует.</summary>
    Task<OccupancyEvent?> GetByIdAsync(Guid occupancyEventId, CancellationToken ct = default);

    /// <summary>Ищет событие по идентификатору с устройства, чтобы повторный запрос мог получить сохранённый результат.</summary>
    Task<OccupancyEvent?> GetByClientEventIdAsync(Guid clientEventId, CancellationToken ct = default);

    /// <summary>Возвращает события занятия и освобождения мест указанным пользователем.</summary>
    Task<IReadOnlyList<OccupancyEvent>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Возвращает события указанного действия по месту, например занятия или освобождения.</summary>
    Task<IReadOnlyList<OccupancyEvent>> GetByOccupancyStatusAsync(OccupancyStatus status, CancellationToken ct = default);

    /// <summary>Возвращает события, полученные из указанного источника.</summary>
    Task<IReadOnlyList<OccupancyEvent>> GetByOccupancySourceAsync(OccupancySource source, CancellationToken ct = default);
}
