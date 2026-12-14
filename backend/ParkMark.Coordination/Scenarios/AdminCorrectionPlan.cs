using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Выбор правила администратора по виду действия над одним местом. Общий шаг слоя: им пользуются действия
/// администратора над местом и исправление места при разборе офлайн-конфликта.
/// </summary>
internal static class AdminCorrectionPlan
{
    /// <summary>
    /// Закрытие и открытие — <see cref="IAdminSpotRules.PlanAvailability"/>; освобождение с вопросом и без —
    /// <see cref="IAdminSpotRules.PlanRelease"/>; назначение — <see cref="IAdminSpotRules.PlanAssign"/>, получатель
    /// <paramref name="assignee"/> обязателен.
    /// </summary>
    public static AdminCorrectionDecision Plan(
        IAdminSpotRules rules,
        AdminAction action,
        SpotFacts facts,
        ActorState? assignee)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(action);

        return action.Action switch
        {
            AdminActionKind.Close or AdminActionKind.Reopen => rules.PlanAvailability(action, facts),
            AdminActionKind.Release or AdminActionKind.ReleaseWithoutAsking => rules.PlanRelease(action, facts),
            AdminActionKind.Assign => rules.PlanAssign(
                action, facts, assignee ?? throw new ArgumentNullException(nameof(assignee), "Назначению нужен получатель.")),
            var kind => throw new InvalidOperationException($"Вид действия {kind} не бывает у действия над местом.")
        };
    }
}
