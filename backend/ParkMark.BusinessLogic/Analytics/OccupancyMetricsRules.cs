using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;

namespace ParkMark.BusinessLogic.Analytics;

/// <summary>
/// Загрузка и доступные места по этажам и интервалам. «Под вопросом» входит в занятость. Входит ли место в доступные,
/// решает <see cref="ICapacityRules.IsFreeCapacity"/> — то же определение, что у брони и карты: общие и закрытые места
/// исключаются. Отсутствующие срезы пропускаются.
/// </summary>
internal sealed class OccupancyMetricsRules(ICapacityRules capacity)
{
    /// <summary>
    /// Считает загрузку на начало каждого интервала окна, для которого есть срез. В отчёт идут только срезы, начало
    /// которых — начало интервала заданного шага внутри окна; остальные к отчёту не относятся. Окно и шаг уже проверены.
    /// </summary>
    /// <exception cref="ArgumentException">Для одной пары этажа и интервала передано несколько срезов.</exception>
    public IReadOnlyList<FloorLoadSample> Aggregate(
        AnalyticsWindow window, TimeSpan bucket, IReadOnlyList<FloorOccupancySnapshot> snapshots)
    {
        var inWindow = snapshots.Where(snapshot => IsBucketStart(window, bucket, snapshot.BucketStart)).ToList();

        var pairs = inWindow.Select(snapshot => (snapshot.FloorId, snapshot.BucketStart.UtcTicks));
        if (pairs.Distinct().Count() != inWindow.Count)
            throw new ArgumentException("Для пары этажа и интервала нужен один срез.", nameof(snapshots));

        return inWindow
            .OrderBy(snapshot => snapshot.FloorId)
            .ThenBy(snapshot => snapshot.BucketStart)
            .Select(Sample)
            .ToList();
    }

    /// <summary>Момент — начало одного из интервалов окна: внутри [From, To) и кратен шагу от начала окна.</summary>
    private static bool IsBucketStart(AnalyticsWindow window, TimeSpan bucket, DateTimeOffset at) =>
        at >= window.From && at < window.To && (at - window.From).Ticks % bucket.Ticks == 0;

    /// <summary>Загрузка этажа по срезу.</summary>
    private FloorLoadSample Sample(FloorOccupancySnapshot snapshot) => new(
        snapshot.FloorId,
        snapshot.BucketStart,
        snapshot.Spots.Count(spot => spot.Status is SpotStatus.Occupied or SpotStatus.Questioned),
        snapshot.Spots.Count(spot => capacity.IsFreeCapacity(spot.Status, spot.IsActive)));
}
