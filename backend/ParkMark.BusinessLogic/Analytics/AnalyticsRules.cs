using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Analytics;

/// <summary>
/// Реализует <see cref="IAnalyticsRules"/>. Проверяет окно и шаг интервала (иначе
/// <see cref="AnalyticsRuleOutcome.InvalidWindow"/>), затем передаёт расчёт <see cref="OccupancyMetricsRules"/> или
/// <see cref="RequestMetricsRules"/>.
/// </summary>
internal sealed class AnalyticsRules(OccupancyMetricsRules occupancy, RequestMetricsRules requests) : IAnalyticsRules
{
    /// <inheritdoc />
    public OccupancyReport CalculateOccupancy(
        AnalyticsWindow window, TimeSpan bucket, IReadOnlyList<FloorOccupancySnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(snapshots);

        if (!IsValid(window) || bucket <= TimeSpan.Zero)
            return OccupancyReport.InvalidWindow();

        return OccupancyReport.Ok(occupancy.Aggregate(window, bucket, snapshots));
    }

    /// <inheritdoc />
    public RequestReport CalculateRequests(AnalyticsWindow window, IReadOnlyList<HistoryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(entries);

        return IsValid(window) ? requests.Calculate(window, entries) : RequestReport.InvalidWindow();
    }

    /// <summary>Окно непустое: начало раньше конца.</summary>
    private static bool IsValid(AnalyticsWindow window) => window.From < window.To;
}
