using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Реализует <see cref="IManualSpotRules"/>: занятие и освобождение — две отдельные проверки. Допуск к занятию —
/// через <see cref="SpotEligibilityRules"/> без учёта закрепления, поэтому чужое закрепление вытесняется, а собственная
/// бронь сотрудника отменяется.
/// </summary>
internal sealed class ManualSpotActionRules(SpotEligibilityRules eligibility) : IManualSpotRules
{
    /// <inheritdoc />
    public SpotDecision EvaluateOccupy(ActorState actor, SpotFacts spot)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(spot);

        var spotId = spot.Spot.Id;

        if (actor.OccupiedSpotId is not null)
            return SpotDecision.Denied(spotId, SpotRuleDenial.AlreadyOccupying);

        if (!eligibility.IsFreeCapacity(spot.Spot.Status, spot.Spot.IsActive))
            return SpotDecision.Denied(spotId, SpotRuleDenial.Unavailable);

        if (!eligibility.IsUsableBy(actor.User, spot))
            return SpotDecision.Denied(spotId, SpotRuleDenial.MissingTag);

        var displacedBookingId = spot.HeldBookingId == actor.ActiveBookingId ? null : spot.HeldBookingId;
        return SpotDecision.Occupy(spotId, displacedBookingId, actor.ActiveBookingId);
    }

    /// <inheritdoc />
    public SpotDecision EvaluateRelease(User user, SpotFacts spot)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(spot);

        var occupiedByUser = spot.Spot.Status is SpotStatus.Occupied or SpotStatus.Questioned
            && spot.Spot.OccupantUserId == user.Id;

        return occupiedByUser
            ? SpotDecision.Release(spot.Spot.Id)
            : SpotDecision.Denied(spot.Spot.Id, SpotRuleDenial.NotOwner);
    }
}
