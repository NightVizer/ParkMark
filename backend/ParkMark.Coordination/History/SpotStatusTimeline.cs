using ParkMark.DataAccess;
using ParkMark.Models;

namespace ParkMark.Coordination.History;

/// <summary>
/// Статус одного места во времени, восстановленный из переходов истории: в момент <c>t</c> — статус «после» последнего
/// перехода не позже <c>t</c>, а до первого перехода — его статус «до». Переходы одного момента (один сценарий, например
/// освобождение администратором и автоматическое разрешение офлайн-конфликта) складываются в цепочку: статус «до»
/// следующего равен статусу «после» предыдущего, а цепочка продолжает соседние моменты.
/// </summary>
internal sealed class SpotStatusTimeline
{
    /// <summary>Больше переходов в один момент по цепочке не упорядочиваются: остаётся порядок записей.</summary>
    private const int MaxChained = 4;

    private readonly IReadOnlyList<Moment> _moments;

    private SpotStatusTimeline(IReadOnlyList<Moment> moments) => _moments = moments;

    /// <summary>Строит статусы мест по переходам; место без переходов в словарь не входит.</summary>
    public static IReadOnlyDictionary<Guid, SpotStatusTimeline> Build(IEnumerable<SpotTransition> transitions)
    {
        ArgumentNullException.ThrowIfNull(transitions);
        return transitions
            .GroupBy(transition => transition.SpotId)
            .ToDictionary(spot => spot.Key, spot => new SpotStatusTimeline(Moments(spot)));
    }

    /// <summary>Статус места в момент <paramref name="at"/>.</summary>
    public SpotStatus StatusAt(DateTimeOffset at)
    {
        var last = _moments.LastOrDefault(moment => moment.At <= at);
        return last is not null ? last.After : _moments[0].Before;
    }

    private static List<Moment> Moments(IEnumerable<SpotTransition> spotTransitions)
    {
        var groups = spotTransitions
            .GroupBy(transition => transition.At.UtcTicks)
            .OrderBy(group => group.Key)
            .Select(group => group.OrderBy(transition => transition.HistoryId).ToList())
            .ToList();
        var moments = new List<Moment>(groups.Count);
        SpotStatus? before = null;
        for (var i = 0; i < groups.Count; i++)
        {
            var next = i + 1 < groups.Count ? groups[i + 1] : null;
            SpotStatus? after = next is not null && next.Select(t => t.PreviousStatus).Distinct().Count() == 1
                ? next[0].PreviousStatus
                : null;
            var chain = Chain(groups[i], before, after);
            moments.Add(new Moment(chain[0].At, chain[0].PreviousStatus, chain[^1].NewStatus));
            before = chain[^1].NewStatus;
        }

        return moments;
    }

    /// <summary>Порядок переходов одного момента, лучше всех продолжающий цепочку статусов.</summary>
    private static IReadOnlyList<SpotTransition> Chain(
        IReadOnlyList<SpotTransition> group,
        SpotStatus? before,
        SpotStatus? after)
    {
        if (group.Count == 1 || group.Count > MaxChained)
            return group;

        return Permutations(group).MaxBy(order => Score(order, before, after))!;
    }

    private static int Score(IReadOnlyList<SpotTransition> order, SpotStatus? before, SpotStatus? after)
    {
        var score = before == order[0].PreviousStatus ? 1 : 0;
        for (var i = 0; i + 1 < order.Count; i++)
            score += order[i].NewStatus == order[i + 1].PreviousStatus ? 1 : 0;
        return score + (after == order[^1].NewStatus ? 1 : 0);
    }

    private static IEnumerable<IReadOnlyList<SpotTransition>> Permutations(IReadOnlyList<SpotTransition> items)
    {
        if (items.Count <= 1)
        {
            yield return items;
            yield break;
        }

        for (var i = 0; i < items.Count; i++)
        {
            var rest = items.Where((_, index) => index != i).ToList();
            foreach (var tail in Permutations(rest))
                yield return [items[i], .. tail];
        }
    }

    /// <summary>Момент переходов: статус места до первого и после последнего из них.</summary>
    private sealed record Moment(DateTimeOffset At, SpotStatus Before, SpotStatus After);
}
