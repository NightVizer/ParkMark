namespace ParkMark.Coordination.ParkingActions;

/// <summary>
/// Действия администратора над местом. Причина обязательна: пустая — <see cref="CoordinationErrorCodes.ValidationFailed"/>.
/// Не администратор — <see cref="CoordinationErrorCodes.Forbidden"/>; места нет —
/// <see cref="CoordinationErrorCodes.SpotNotFound"/>; действие, которое ничего не меняет, —
/// <see cref="CoordinationErrorCodes.TransitionNotAllowed"/>. Последствия для броней, уведомления и история
/// применяются в той же транзакции.
/// </summary>
public interface IAdminSpotCoordinator
{
    /// <summary>
    /// Закрывает открытое место. Занятое закрывается без освобождения; скрытое закрепление на месте вытесняется.
    /// </summary>
    Task<ScenarioResult<AdminSpotActionView>> CloseSpotAsync(Guid adminId, Guid spotId, string reason, CancellationToken ct);

    /// <summary>Открывает закрытое место: оно возвращается во вместимость, виртуальная очередь продвигается.</summary>
    Task<ScenarioResult<AdminSpotActionView>> ReopenSpotAsync(Guid adminId, Guid spotId, string reason, CancellationToken ct);

    /// <summary>
    /// Освобождает занятое место. По умолчанию владельцу уходит вопрос администратора, а место остаётся занятым до
    /// ответа; повтор при открытом вопросе о том же занятии возвращает прежний вопрос без второго уведомления.
    /// <paramref name="doNotAskOwner"/> — освобождение сразу: владелец уведомлён, назначенная бронь завершена.
    /// </summary>
    Task<ScenarioResult<AdminSpotActionView>> ReleaseSpotAsync(
        Guid adminId,
        Guid spotId,
        string reason,
        bool doNotAskOwner,
        CancellationToken ct);

    /// <summary>
    /// Назначает свободное подходящее место сотруднику <paramref name="targetUserId"/> или, без него, себе: бронь
    /// получателя отменяется, чужое скрытое закрепление вытесняется. Получатель уже занимает место —
    /// <see cref="CoordinationErrorCodes.TransitionNotAllowed"/>; место не подходит по меткам —
    /// <see cref="CoordinationErrorCodes.SpotNotAllowed"/>; получателя нет — <see cref="CoordinationErrorCodes.UserNotFound"/>.
    /// </summary>
    Task<ScenarioResult<AdminSpotActionView>> AssignSpotAsync(
        Guid adminId,
        Guid spotId,
        Guid? targetUserId,
        string reason,
        CancellationToken ct);

    /// <summary>
    /// «Освободить все»: снимает занятия со всех занятых мест парковки, каждому, чьё занятие снято, — уведомление,
    /// назначенные брони завершаются, ожидающие брони не трогаются.
    /// </summary>
    Task<ScenarioResult<ReleaseAllView>> ReleaseAllAsync(Guid adminId, string reason, CancellationToken ct);
}
