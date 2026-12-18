namespace ParkMark.Coordination.Offline;

/// <summary>
/// Разбор офлайн-конфликтов администратором. Не администратор — <see cref="CoordinationErrorCodes.Forbidden"/>.
/// </summary>
public interface IConflictAdminCoordinator
{
    /// <summary>
    /// Страница офлайн-конфликтов, новые первыми: открытые, разрешённые или все. Размер страницы меньше 1 и испорченный
    /// курсор — <see cref="CoordinationErrorCodes.ValidationFailed"/>.
    /// </summary>
    Task<ScenarioResult<PageView<ConflictView>>> ListConflictsAsync(
        Guid adminId,
        ConflictQuery query,
        CancellationToken ct);

    /// <summary>
    /// Закрывает открытый конфликт решением администратора, без исправления места или с ним. Исправление пишется
    /// отдельной записью истории, решение ссылается на неё; «Назначить» отдаёт место автору конфликта; исправление не
    /// разрешает этот же конфликт автоматически. Остальные администраторы получают уведомление «Офлайн-конфликт
    /// разрешён», разрешивший — нет. Пустая причина — <see cref="CoordinationErrorCodes.ValidationFailed"/>;
    /// конфликта нет — <see cref="CoordinationErrorCodes.ConflictNotFound"/>; уже разрешён —
    /// <see cref="CoordinationErrorCodes.ConflictAlreadyResolved"/>; исправление недопустимо —
    /// <see cref="CoordinationErrorCodes.TransitionNotAllowed"/> или <see cref="CoordinationErrorCodes.SpotNotAllowed"/>.
    /// </summary>
    Task<ScenarioResult<ConflictView>> ResolveConflictAsync(
        Guid adminId,
        Guid historyId,
        ResolveConflictCommand command,
        CancellationToken ct);
}
