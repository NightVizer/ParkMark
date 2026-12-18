using ParkMark.DataAccess;

namespace ParkMark.Coordination.History;

/// <summary>
/// Закрыто ли одно место во времени, восстановленное из закрытий и открытий в истории действий администратора: в момент
/// <c>t</c> — по последней смене не позже <c>t</c>, а до первой смены — обратное ей.
/// </summary>
internal sealed class SpotAvailabilityTimeline
{
    private readonly IReadOnlyList<SpotAvailabilityChange> _changes;

    private SpotAvailabilityTimeline(IReadOnlyList<SpotAvailabilityChange> changes) => _changes = changes;

    /// <summary>Строит закрытие мест по сменам; место без смен в словарь не входит.</summary>
    public static IReadOnlyDictionary<Guid, SpotAvailabilityTimeline> Build(IEnumerable<SpotAvailabilityChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        return changes
            .GroupBy(change => change.SpotId)
            .ToDictionary(
                spot => spot.Key,
                spot => new SpotAvailabilityTimeline(spot
                    .OrderBy(change => change.At.UtcTicks)
                    .ThenBy(change => change.HistoryId)
                    .ToList()));
    }

    /// <summary>Активно ли место (не закрыто администратором) в момент <paramref name="at"/>.</summary>
    public bool IsActiveAt(DateTimeOffset at)
    {
        var last = _changes.LastOrDefault(change => change.At <= at);
        return last?.IsActive ?? !_changes[0].IsActive;
    }
}
