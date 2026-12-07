using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Реализует <see cref="IManualSpotRules"/>: занятие и освобождение — две отдельные проверки. Допуск к занятию —
/// через <see cref="SpotEligibilityRules"/> без учёта закрепления, поэтому чужое закрепление вытесняется.
/// </summary>
internal sealed class ManualSpotActionRules(SpotEligibilityRules eligibility) : IManualSpotRules
{
    /// <inheritdoc />
    public SpotDecision EvaluateOccupy(ActorState actor, SpotFacts spot)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(spot);

        var spotId = spot.Spot.Id;
        var holdsThisSpot = actor.ActiveBookingId is { } bookingId && spot.HeldBookingId == bookingId;
        var onlyHoldsThisSpot = holdsThisSpot && actor.OccupiedSpotId is null;

        if (actor.HasActiveState && !onlyHoldsThisSpot)
            return SpotDecision.Denied(spotId, SpotRuleDenial.ActiveState);

        if (!eligibility.IsFreeCapacity(spot.Spot.Status, spot.Spot.IsActive))
            return SpotDecision.Denied(spotId, SpotRuleDenial.Unavailable);

        if (!eligibility.IsUsableBy(actor.User, spot))
            return SpotDecision.Denied(spotId, SpotRuleDenial.MissingTag);

        return SpotDecision.Occupy(spotId, holdsThisSpot ? null : spot.HeldBookingId);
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
