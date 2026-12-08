using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Analytics;

/// <summary>Принятые запросы брони и отказы «Мест нет» за окно: отбор, классификация, подсчёт.</summary>
internal sealed class RequestMetricsRules(BookingRequestClassifier classifier)
{
    /// <summary>
    /// Отбирает записи окна [From, To) без дублей по идентификатору записи, классифицирует их и считает принятые запросы
    /// и отказы «Мест нет». Создание брони записывается в историю один раз, в том числе для виртуальной брони.
    /// Окно уже проверено.
    /// </summary>
    public RequestReport Calculate(AnalyticsWindow window, IReadOnlyList<HistoryEntry> entries)
    {
        var classes = entries
            .Where(entry => entry.CreatedAt >= window.From && entry.CreatedAt < window.To)
            .DistinctBy(entry => entry.Id)
            .Select(classifier.Classify)
            .ToList();

        return RequestReport.Ok(
            classes.Count(category => category == BookingRequestClass.Accepted),
            classes.Count(category => category == BookingRequestClass.RefusedNoSpots));
    }
}
