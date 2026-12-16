namespace ParkMark.Coordination.History;

/// <summary>
/// История и аналитика администратора; чтение без транзакции. Не администратор —
/// <see cref="CoordinationErrorCodes.Forbidden"/>.
/// </summary>
public interface IHistoryCoordinator
{
    /// <summary>
    /// Страница записей истории парковки, новые первыми, по периоду, этажу и строке поиска. Запись старше срока хранения
    /// показывается обезличенной и по ФИО и ID сотрудника не находится. Размер страницы меньше 1, испорченный курсор и
    /// перевёрнутый период — <see cref="CoordinationErrorCodes.ValidationFailed"/>. Строка поиска не журналируется.
    /// </summary>
    Task<ScenarioResult<PageView<HistoryItemView>>> SearchAsync(Guid adminId, HistoryQuery query, CancellationToken ct);

    /// <summary>Детали записи истории. Записи нет — <see cref="CoordinationErrorCodes.HistoryNotFound"/>.</summary>
    Task<ScenarioResult<HistoryDetailsView>> GetAsync(Guid adminId, Guid historyId, CancellationToken ct);

    /// <summary>
    /// Загрузка по этажам на начало каждого интервала окна; срезы этажей восстанавливаются из истории переходов мест.
    /// Закрытие места для прошлых интервалов берётся по текущему состоянию места: история его не хранит. Пустое или
    /// перевёрнутое окно и неположительный интервал — <see cref="CoordinationErrorCodes.ValidationFailed"/>.
    /// </summary>
    Task<ScenarioResult<OccupancyAnalyticsView>> GetOccupancyAsync(
        Guid adminId,
        AnalyticsRange range,
        CancellationToken ct);

    /// <summary>
    /// Принятые запросы брони и отказы «Мест нет» за окно. Пустое или перевёрнутое окно —
    /// <see cref="CoordinationErrorCodes.ValidationFailed"/>.
    /// </summary>
    Task<ScenarioResult<RequestAnalyticsView>> GetRequestsAsync(
        Guid adminId,
        AnalyticsRange range,
        CancellationToken ct);
}
