namespace ParkMark.Coordination.ParkingActions;

/// <summary>
/// «Занял» и «Освободить». Повтор с тем же идентификатором клиентского события возвращает первый результат и ничего
/// не применяет; идентификатор чужой отметки — другого пользователя, места или действия — даёт
/// <see cref="CoordinationErrorCodes.ValidationFailed"/>. Отказ ничего не сохраняет.
/// </summary>
public interface IOccupancyCoordinator
{
    /// <summary>
    /// Занимает свободное подходящее место. Отказы: <see cref="CoordinationErrorCodes.SpotNotFound"/>,
    /// <see cref="CoordinationErrorCodes.SpotNotFree"/>, <see cref="CoordinationErrorCodes.SpotUnavailable"/>,
    /// <see cref="CoordinationErrorCodes.SpotNotAllowed"/>, <see cref="CoordinationErrorCodes.AlreadyOccupying"/>.
    /// </summary>
    Task<ScenarioResult<OccupancyResultView>> OccupyAsync(
        Guid userId,
        Guid spotId,
        ManualActionCommand command,
        CancellationToken ct);

    /// <summary>
    /// Освобождает своё место, в том числе «под вопросом». Чужое или незанятое место —
    /// <see cref="CoordinationErrorCodes.NotYourSpot"/>.
    /// </summary>
    Task<ScenarioResult<OccupancyResultView>> ReleaseAsync(
        Guid userId,
        Guid spotId,
        ManualActionCommand command,
        CancellationToken ct);

    /// <summary>
    /// Ответ владельца занятия на ночной вопрос: «ещё здесь» (<paramref name="stillHere"/>) продлевает занятие на
    /// следующий день и снимает отметку «под вопросом» без уведомления, «уехал» освобождает место, завершает назначенную
    /// бронь и уведомляет владельца об итоге. Ответить можно и после смены даты, пока то же занятие «под вопросом».
    /// Место не ждёт ответа — <see cref="CoordinationErrorCodes.NightCheckNotPending"/>; отвечает не владелец занятия —
    /// <see cref="CoordinationErrorCodes.NotYourSpot"/>; места нет — <see cref="CoordinationErrorCodes.SpotNotFound"/>.
    /// </summary>
    Task<ScenarioResult<OccupancyResultView>> AnswerNightCheckAsync(
        Guid userId,
        Guid spotId,
        bool stillHere,
        CancellationToken ct);

    /// <summary>
    /// Ответ владельца занятия на вопрос администратора: «уберу» (<paramref name="willMove"/>) сразу освобождает место
    /// и завершает назначенную бронь, «нет» сохраняет занятие; в обоих случаях вопрос закрывается с ответом. Нет
    /// открытого вопроса о текущем занятии — <see cref="CoordinationErrorCodes.MoveQuestionNotPending"/>; отвечает не
    /// адресат — <see cref="CoordinationErrorCodes.NotYourSpot"/>; места нет — <see cref="CoordinationErrorCodes.SpotNotFound"/>.
    /// </summary>
    Task<ScenarioResult<OccupancyResultView>> AnswerMoveRequestAsync(
        Guid userId,
        Guid spotId,
        bool willMove,
        CancellationToken ct);
}
