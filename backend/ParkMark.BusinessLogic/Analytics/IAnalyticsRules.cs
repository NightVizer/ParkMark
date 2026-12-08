using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Analytics;

/// <summary>
/// Внешний контракт аналитики: загрузка и доступные места по этажам и интервалам, принятые запросы брони и отказы
/// «Мест нет» за окно времени. Доступ к отчёту проверяет координация; она же отбирает факты одной парковки.
/// Отказы без брони отбираются по парковке события, но <see cref="HistoryEntry"/> её пока не хранит — это расхождение
/// с моделями и БД вынесено владельцам этих слоёв.
/// </summary>
public interface IAnalyticsRules
{
    /// <summary>
    /// Считает занятые и доступные места по этажам и интервалам шага <paramref name="bucket"/>. Окно пустое или
    /// перевёрнутое либо шаг не положителен — <see cref="AnalyticsRuleOutcome.InvalidWindow"/>.
    /// </summary>
    OccupancyReport CalculateOccupancy(AnalyticsWindow window, TimeSpan bucket, IReadOnlyList<FloorOccupancySnapshot> snapshots);

    /// <summary>
    /// Считает принятые запросы на создание брони и отказы «Мест нет» по записям истории окна. Окно пустое или
    /// перевёрнутое — <see cref="AnalyticsRuleOutcome.InvalidWindow"/>.
    /// </summary>
    RequestReport CalculateRequests(AnalyticsWindow window, IReadOnlyList<HistoryEntry> entries);
}
