namespace ParkMark.Coordination.Offline;

/// <summary>
/// Приём очереди офлайн-действий сотрудника. Действия применяются по возрастанию <see cref="OfflineEventCommand.Sequence"/>,
/// каждое в своей транзакции: исход одного не откатывает уже принятые. Отклонённое действие — не отказ метода.
/// </summary>
public interface IOfflineSyncCoordinator
{
    /// <summary>
    /// Принимает очередь и возвращает исход каждого действия и время сервера. Принятое действие применяется как онлайн
    /// «Занял» или «Освободить»; невыполнимое по правилам места становится офлайн-конфликтом: место не меняется, всем
    /// администраторам уходит уведомление. Без прав — отклонено с <see cref="CoordinationErrorCodes.Forbidden"/>
    /// (действие сохраняется); места нет — отклонено с <see cref="CoordinationErrorCodes.SpotNotFound"/> (не
    /// сохраняется). Повтор с тем же идентификатором клиентского события возвращает первый исход и ничего не применяет;
    /// идентификатор чужого действия — отклонено с <see cref="CoordinationErrorCodes.ValidationFailed"/>. Пользователя
    /// нет — <see cref="CoordinationErrorCodes.Unauthenticated"/>.
    /// </summary>
    Task<ScenarioResult<OfflineSyncView>> SubmitAsync(
        Guid userId,
        IReadOnlyList<OfflineEventCommand> events,
        CancellationToken ct);
}
