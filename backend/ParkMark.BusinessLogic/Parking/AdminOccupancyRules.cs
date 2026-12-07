using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Действия администратора с занятием места: освобождение с вопросом или без, назначение и «Освободить все».
/// Занятым считается место со статусом Occupied или Questioned, в том числе закрытое без освобождения.
/// </summary>
internal sealed class AdminOccupancyRules(SpotEligibilityRules eligibility)
{
    /// <summary>Вопрос владельцу (Release) или освобождение без вопроса (ReleaseWithoutAsking) занятого места.</summary>
    public AdminCorrectionDecision PlanRelease(AdminAction action, SpotFacts facts)
    {
        var spot = facts.Spot;
        var reason = action.Reason!;

        if (OccupantOf(facts) is not { } ownerId)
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

        if (assignee.OccupiedSpotId is not null)
            return AdminCorrectionDecision.Denied([spot.Id], reason, SpotRuleDenial.AlreadyOccupying);

        if (!eligibility.IsFreeCapacity(spot.Status, spot.IsActive))
            return AdminCorrectionDecision.Denied([spot.Id], reason, SpotRuleDenial.Unavailable);

        if (!eligibility.IsUsableBy(assignee.User, facts))
            return AdminCorrectionDecision.Denied([spot.Id], reason, SpotRuleDenial.MissingTag);

        IReadOnlyList<Guid> displaced = facts.HeldBookingId is { } held && held != assignee.ActiveBookingId ? [held] : [];
        return AdminCorrectionDecision.Assign(spot.Id, reason, assignee.User.Id, displaced, assignee.ActiveBookingId);
    }

    /// <summary>Собирает занятые места парковки, их владельцев и назначенные брони в порядке фактов.</summary>
    public AdminCorrectionDecision PlanReleaseAll(Guid parkingId, string reason, IReadOnlyList<SpotFacts> spots)
    {
        var released = spots
            .Where(facts => facts.ParkingId == parkingId)
            .Select(facts => (Facts: facts, OwnerId: OccupantOf(facts)))
            .Where(item => item.OwnerId is not null)
            .ToList();

        return AdminCorrectionDecision.ReleaseAll(
            released.Select(item => item.Facts.Spot.Id).ToList(),
            reason,
            released.Select(item => item.OwnerId!.Value).ToList(),
            released.SelectMany(item => AssignedBookingOf(item.Facts)).ToList());
    }

    /// <summary>Владелец занятия места, если место занято (в том числе «под вопросом»).</summary>
    private static Guid? OccupantOf(SpotFacts facts) =>
        facts.Spot.Status is SpotStatus.Occupied or SpotStatus.Questioned ? facts.Spot.OccupantUserId : null;

    /// <summary>Назначенная бронь места списком из одного элемента или пустым списком.</summary>
    private static IReadOnlyList<Guid> AssignedBookingOf(SpotFacts facts) =>
        facts.AssignedBookingId is { } bookingId ? [bookingId] : [];
}
