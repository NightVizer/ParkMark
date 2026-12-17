using ParkMark.Coordination.Accounts;
using ParkMark.Models;

namespace ParkMark.Coordination.Offline;

/// <summary>Офлайн-действие из очереди устройства.</summary>
/// <param name="ClientEventId">Идентификатор действия на устройстве; по нему повтор получает первый исход.</param>
/// <param name="Sequence">Порядковый номер в очереди: действия применяются по его возрастанию.</param>
/// <param name="Action">«Занял» или «Освободить».</param>
/// <param name="SpotId">Место действия.</param>
/// <param name="DeviceCreatedAt">Когда действие сделали на устройстве; приём не ограничивает.</param>
public sealed record OfflineEventCommand(
    Guid ClientEventId,
    int Sequence,
    OccupancyStatus Action,
    Guid SpotId,
    DateTimeOffset DeviceCreatedAt);

/// <summary>Итог приёма очереди офлайн-действий.</summary>
/// <param name="Results">Исход каждого действия в порядке очереди.</param>
/// <param name="ServerTime">Время сервера после приёма.</param>
public sealed record OfflineSyncView(IReadOnlyList<OfflineEventResultView> Results, DateTimeOffset ServerTime);

/// <summary>Исход одного офлайн-действия.</summary>
/// <param name="Result">Принято, отклонено или офлайн-конфликт.</param>
/// <param name="ReasonCode">Код причины: у отклонённого и у конфликта; у принятого — нет.</param>
public sealed record OfflineEventResultView(Guid ClientEventId, SyncResult Result, string? ReasonCode);

/// <summary>Какие офлайн-конфликты показывать.</summary>
public enum ConflictState
{
    /// <summary>Ещё не разрешённые.</summary>
    Open,

    /// <summary>Разрешённые администратором или автоматически.</summary>
    Resolved
}

/// <summary>Запрос страницы офлайн-конфликтов.</summary>
/// <param name="State">Открытые или разрешённые; <see langword="null"/> — все.</param>
/// <param name="Cursor">Курсор следующей страницы из прошлого ответа.</param>
/// <param name="Limit">Размер страницы; без него — размер по умолчанию.</param>
public sealed record ConflictQuery(ConflictState? State = null, string? Cursor = null, int? Limit = null);

/// <summary>Решение администратора по офлайн-конфликту.</summary>
/// <param name="Reason">Причина решения; обязательна.</param>
/// <param name="Correction">Исправление места или <see langword="null"/> — закрыть без исправления.</param>
public sealed record ResolveConflictCommand(string Reason, AdminActionKind? Correction = null);

/// <summary>Офлайн-конфликт глазами администратора.</summary>
/// <param name="HistoryId">Запись истории OfflineConflictDetected — идентификатор конфликта.</param>
/// <param name="CreatedAt">Когда конфликт зарегистрирован на сервере.</param>
/// <param name="Action">Действие сотрудника: «Занял» или «Освободить».</param>
/// <param name="ReasonCode">Код причины, по которой действие стало конфликтом.</param>
/// <param name="Spot">Место конфликта в текущем состоянии.</param>
/// <param name="User">Автор действия.</param>
/// <param name="Resolved">Конфликт разрешён.</param>
/// <param name="Resolution">Разрешение или <see langword="null"/>, пока конфликт открыт.</param>
public sealed record ConflictView(
    Guid HistoryId,
    DateTimeOffset CreatedAt,
    OccupancyStatus Action,
    string? ReasonCode,
    SpotRefView Spot,
    UserSummaryView? User,
    bool Resolved,
    ConflictResolutionView? Resolution);

/// <summary>Разрешение офлайн-конфликта.</summary>
/// <param name="HistoryId">Запись истории OfflineConflictResolved.</param>
/// <param name="ResolvedAt">Когда конфликт разрешён.</param>
/// <param name="ResolvedBy">Администратор; <see langword="null"/> — разрешён автоматически.</param>
/// <param name="Reason">Причина решения администратора; у автоматического разрешения нет.</param>
/// <param name="CorrectionHistoryId">Запись истории исправления места, на которую ссылается решение, если оно было.</param>
public sealed record ConflictResolutionView(
    Guid HistoryId,
    DateTimeOffset ResolvedAt,
    UserSummaryView? ResolvedBy,
    string? Reason,
    Guid? CorrectionHistoryId);
