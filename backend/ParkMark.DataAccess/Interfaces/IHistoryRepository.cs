using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface IHistoryRepository
{
    /// <summary>Добавляет запись истории вместе с деталями для сохранения при фиксации транзакции.</summary>
    Task AddAsync(HistoryEntry historyEntry, CancellationToken ct = default);

    /// <summary>Возвращает запись истории по идентификатору или <see langword="null"/>, если запись отсутствует.</summary>
    Task<HistoryEntry?> GetByIdAsync(Guid historyId, CancellationToken ct = default);

    /// <summary>Возвращает страницу записей истории по идентификатору инициатора.</summary>
    Task<RepositoryPage<HistoryEntry>> GetByUserIdAsync(
        Guid userId, string? cursor, int limit, CancellationToken ct = default);

    /// <summary>Возвращает страницу записей истории с указанным видом деталей.</summary>
    Task<RepositoryPage<HistoryEntry>> GetByDetailsKindAsync(
        HistoryDetailKind detailKind, string? cursor, int limit, CancellationToken ct = default);

    /// <summary>
    /// Возвращает страницу офлайн-конфликтов — записей OfflineConflictDetected, новые первыми: <paramref name="open"/>
    /// <see langword="true"/> — без записи разрешения, ссылающейся на конфликт; <see langword="false"/> — с ней;
    /// <see langword="null"/> — все. Некорректный <paramref name="cursor"/> даёт <see cref="ArgumentException"/> с
    /// именем параметра <c>cursor</c>.
    /// </summary>
    Task<RepositoryPage<HistoryEntry>> GetConflictsAsync(
        bool? open, string? cursor, int limit, CancellationToken ct = default);

    /// <summary>
    /// Возвращает разрешение конфликта — запись OfflineConflictResolved со ссылкой на <paramref name="conflictHistoryId"/>
    /// — или <see langword="null"/>, если конфликт открыт.
    /// </summary>
    Task<HistoryEntry?> GetConflictResolutionAsync(Guid conflictHistoryId, CancellationToken ct = default);

    /// <summary>
    /// Возвращает открытые офлайн-конфликты места, зарегистрированные не раньше <paramref name="since"/>, в порядке
    /// регистрации: по времени записи, затем по идентификатору.
    /// </summary>
    Task<IReadOnlyList<HistoryEntry>> GetOpenConflictsBySpotAsync(
        Guid spotId, DateTimeOffset since, CancellationToken ct = default);

    /// <summary>Возвращает страницу записей истории с указанным статусом.</summary>
    Task<RepositoryPage<HistoryEntry>> GetByHistoryStatusAsync(
        HistoryStatus status, string? cursor, int limit, CancellationToken ct = default);
}
