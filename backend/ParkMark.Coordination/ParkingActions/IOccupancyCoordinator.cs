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
}
