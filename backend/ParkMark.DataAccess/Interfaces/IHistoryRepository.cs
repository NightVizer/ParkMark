using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface IHistoryRepository
{
    /// <summary>Добавляет запись истории вместе с деталями для сохранения при фиксации транзакции.</summary>
    Task AddAsync(HistoryEntry historyEntry, CancellationToken ct = default);

    /// <summary>Возвращает запись истории по идентификатору или <see langword="null"/>, если запись отсутствует.</summary>
    Task<HistoryEntry?> GetByIdAsync(Guid historyId, CancellationToken ct = default);

    /// <summary>
    /// Возвращает идентификатор последней сохранённой записи истории о брони <paramref name="bookingId"/> или
    /// <see langword="null"/>, если записей нет.
    /// </summary>
    Task<Guid?> GetLatestBookingEntryIdAsync(Guid bookingId, CancellationToken ct = default);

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

    /// <summary>
    /// Ищет записи истории по фильтрам, новые первыми, постранично. Некорректный <paramref name="cursor"/> даёт
    /// <see cref="ArgumentException"/> с именем параметра <c>cursor</c>.
    /// </summary>
    Task<RepositoryPage<HistoryEntry>> SearchAsync(
        HistorySearchFilter filter, string? cursor, int limit, CancellationToken ct = default);

    /// <summary>
    /// Возвращает записи парковки с действием <paramref name="actionType"/> за окно [<paramref name="from"/>,
    /// <paramref name="to"/>) с деталями.
    /// </summary>
    Task<IReadOnlyList<HistoryEntry>> GetByActionAsync(
        Guid parkingId,
        HistoryActionType actionType,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default);

    /// <summary>
    /// Возвращает переходы мест парковки (записи с деталями отметки или действия администратора), нужные, чтобы
    /// восстановить статус каждого места в любой момент окна [<paramref name="from"/>, <paramref name="to"/>): у каждого
    /// места — все переходы последнего момента не позже <paramref name="from"/>, все переходы внутри окна и все переходы
    /// первого момента не раньше <paramref name="to"/>. Упорядочены по месту и времени.
    /// </summary>
    Task<IReadOnlyList<SpotTransition>> GetSpotTransitionsAsync(
        Guid parkingId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default);

    /// <summary>
    /// Возвращает закрытия и открытия мест парковки по записям действий администратора, нужные, чтобы восстановить,
    /// закрыто ли место в любой момент окна [<paramref name="from"/>, <paramref name="to"/>): у каждого места — последнюю
    /// смену не позже <paramref name="from"/>, все смены внутри окна и первую смену не раньше <paramref name="to"/>.
    /// Закрытие — запись с видом действия Close, открытие — Reopen. У записи без вида действия (сделанной до его
    /// появления) закрытием считается переход «свободно → недоступно», открытием — «недоступно → свободно»; прочие такие
    /// записи не отличить от других действий, и они не возвращаются. Упорядочены по месту и времени.
    /// </summary>
    Task<IReadOnlyList<SpotClosingChange>> GetSpotClosingChangesAsync(
        Guid parkingId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default);

    /// <summary>Возвращает страницу записей истории с указанным статусом.</summary>
    Task<RepositoryPage<HistoryEntry>> GetByHistoryStatusAsync(
        HistoryStatus status, string? cursor, int limit, CancellationToken ct = default);
}
