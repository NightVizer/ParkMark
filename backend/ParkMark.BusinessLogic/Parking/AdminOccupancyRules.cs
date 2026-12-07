using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Действия администратора с занятием места: освобождение с вопросом или без, назначение и «Освободить все».
/// Занятость места — <see cref="SpotEligibilityRules.OccupantOf"/>, допуск к назначению — общий с «Занял».
/// </summary>
internal sealed class AdminOccupancyRules(SpotEligibilityRules eligibility)
{
    /// <summary>Вопрос владельцу (Release) или освобождение без вопроса (ReleaseWithoutAsking) занятого места.</summary>
    public AdminCorrectionDecision PlanRelease(AdminAction action, SpotFacts facts)
    {
        var spot = facts.Spot;
        var reason = action.Reason!;

        if (eligibility.OccupantOf(facts) is not { } ownerId)
            return AdminCorrectionDecision.Denied([spot.Id], reason, SpotRuleDenial.InvalidAction);

        return action.Action == AdminActionKind.Release
            ? AdminCorrectionDecision.AskOwner(spot.Id, reason, ownerId)
            : AdminCorrectionDecision.Release(spot.Id, reason, ownerId, AssignedBookingOf(facts));
    }

    /// <summary>
    /// Назначение места по правилам ручного «Занял»: отказ, если получатель уже занимает место, затем по вместимости,
    /// затем по меткам. Бронь получателя отменяется, чужое закрепление вытесняется.
    /// </summary>
    public AdminCorrectionDecision PlanAssign(AdminAction action, SpotFacts facts, ActorState assignee)
    {
        var spot = facts.Spot;
        var reason = action.Reason!;

        if (eligibility.OccupyDenial(assignee, facts) is { } denial)
            return AdminCorrectionDecision.Denied([spot.Id], reason, denial);

        IReadOnlyList<Guid> displaced = eligibility.DisplacedHold(assignee, facts) is { } held ? [held] : [];
        return AdminCorrectionDecision.Assign(spot.Id, reason, assignee.User.Id, displaced, assignee.ActiveBookingId);
    }

    /// <summary>Собирает занятые места парковки, их владельцев и назначенные брони в порядке фактов.</summary>
    public AdminCorrectionDecision PlanReleaseAll(Guid parkingId, string reason, IReadOnlyList<SpotFacts> spots)
    {
        var released = spots
            .Where(facts => facts.ParkingId == parkingId)
            .Select(facts => (Facts: facts, OwnerId: eligibility.OccupantOf(facts)))
            .Where(item => item.OwnerId is not null)
            .ToList();

        return AdminCorrectionDecision.ReleaseAll(
            released.Select(item => item.Facts.Spot.Id).ToList(),
            reason,
            released.Select(item => item.OwnerId!.Value).ToList(),
            released.SelectMany(item => AssignedBookingOf(item.Facts)).ToList());
    }

    /// <summary>Назначенная бронь места списком из одного элемента или пустым списком.</summary>
    private static IReadOnlyList<Guid> AssignedBookingOf(SpotFacts facts) =>
        facts.AssignedBookingId is { } bookingId ? [bookingId] : [];
}
