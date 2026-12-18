using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Offline;

/// <summary>
/// Реализует <see cref="IOfflineActionRules"/>. Проверку места выбирает по <see cref="OccupancyEvent.Status"/>:
/// «Занял» — <see cref="IManualSpotRules.EvaluateOccupy"/>, «Освободить» — <see cref="IManualSpotRules.EvaluateRelease"/>,
/// поэтому исход тот же, что и онлайн. При первом получении любой отказ правил места — конфликт (решение пользователя
/// 2026-12-07); перепроверку и закрытие конфликта решает <see cref="OfflineConflictRules"/>.
/// </summary>
internal sealed class OfflineActionRules(IManualSpotRules spots, OfflineConflictRules conflicts) : IOfflineActionRules
{
    /// <inheritdoc />
    public OfflineActionDecision Receive(OccupancyEvent action, ActorState actor, SpotFacts? current, bool permitted)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(actor);
        if (!action.HasSource(OccupancySource.Offline))
            throw new ArgumentException("Правила принимают только офлайн-событие.", nameof(action));
        if (action.SyncResult is not null)
            throw new ArgumentException("Повтор события с записанным результатом обрабатывает координация.", nameof(action));
        EnsureSameUserAndSpot(action, actor, current);

        if (!permitted)
            return OfflineActionDecision.Rejected(OfflineRuleDenial.NotPermitted);
        if (current is null)
            return OfflineActionDecision.Rejected(OfflineRuleDenial.SpotNotFound);

        var spot = Evaluate(action, actor, current);
        return spot.Outcome == SpotRuleOutcome.Denied
            ? OfflineActionDecision.OpenConflict(spot)
            : OfflineActionDecision.Apply(spot);
    }

    /// <inheritdoc />
    public OfflineActionDecision Recheck(
        OfflineConflictFacts conflict,
        ActorState actor,
        SpotFacts? current,
        OccupancyQuestion? openQuestion,
        bool permitted,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(conflict);
        ArgumentNullException.ThrowIfNull(actor);
        if (!conflict.IsOpen)
            throw new ArgumentException("Перепроверяется только открытый конфликт.", nameof(conflict));
        EnsureSameUserAndSpot(conflict.Action, actor, current);
        if (current is not null && current.ParkingId != conflict.ParkingId)
            throw new ArgumentException("Место относится к другой парковке.", nameof(current));
        if (openQuestion is not null && openQuestion.SpotId != conflict.Action.SpotId)
            throw new ArgumentException("Вопрос относится к другому месту.", nameof(openQuestion));

        var evaluate = conflicts.CanRetry(conflict, today)
            && permitted
            && current is not null
            && !OfflineConflictRules.PrecedesCurrentOccupancy(conflict, current)
            && !conflicts.AwaitsOwnerAnswer(current, openQuestion);

        var spot = evaluate ? Evaluate(conflict.Action, actor, current!) : null;
        return conflicts.DecideRecheck(conflict, permitted, spot);
    }

    /// <inheritdoc />
    public OfflineActionDecision ResolveByAdmin(
        OfflineConflictFacts conflict,
        Guid adminId,
        AppliedSpotCorrection? correction,
        string? reason)
    {
        ArgumentNullException.ThrowIfNull(conflict);

        return conflicts.Resolve(conflict, adminId, correction, reason);
    }

    /// <summary>Проверяет действие правилами места по его виду — так же, как онлайн «Занял» и «Освободить».</summary>
    private SpotDecision Evaluate(OccupancyEvent action, ActorState actor, SpotFacts current) => action.Status switch
    {
        OccupancyStatus.Occupy => spots.EvaluateOccupy(actor, current),
        OccupancyStatus.Release => spots.EvaluateRelease(actor.User, current),
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    /// <summary>Событие должно принадлежать пользователю фактов и относиться к месту фактов.</summary>
    private static void EnsureSameUserAndSpot(OccupancyEvent action, ActorState actor, SpotFacts? current)
    {
        if (action.UserId != actor.User.Id)
            throw new ArgumentException("Событие принадлежит другому пользователю.", nameof(actor));
        if (current is not null && current.Spot.Id != action.SpotId)
            throw new ArgumentException("Событие относится к другому месту.", nameof(current));
    }
}
