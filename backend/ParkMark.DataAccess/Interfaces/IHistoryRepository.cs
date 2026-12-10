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

    /// <summary>Возвращает страницу записей истории с указанным статусом.</summary>
    Task<RepositoryPage<HistoryEntry>> GetByHistoryStatusAsync(
        HistoryStatus status, string? cursor, int limit, CancellationToken ct = default);
}
