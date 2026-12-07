using ParkMark.BusinessLogic.Access;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Реализует <see cref="IManualSpotRules"/>: занятие и освобождение — две отдельные проверки. Допуск к занятию —
/// общий с назначением администратором (<see cref="SpotEligibilityRules.OccupyDenial"/>) и без учёта закрепления,
/// поэтому чужое закрепление вытесняется, а собственная бронь сотрудника отменяется.
/// </summary>
internal sealed class ManualSpotActionRules(SpotEligibilityRules eligibility) : IManualSpotRules
{
    /// <inheritdoc />
    public SpotDecision EvaluateOccupy(ActorState actor, SpotFacts spot)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(spot);

        var spotId = spot.Spot.Id;

        return eligibility.OccupyDenial(actor, spot) is { } denial
            ? SpotDecision.Denied(spotId, denial)
            : SpotDecision.Occupy(spotId, eligibility.DisplacedHold(actor, spot), actor.ActiveBookingId);
    }

    /// <inheritdoc />
    public SpotDecision EvaluateRelease(User user, SpotFacts spot)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(spot);

        var occupiedByUser = eligibility.OccupantOf(spot) == user.Id;

        return occupiedByUser
            ? SpotDecision.Release(spot.Spot.Id)
            : SpotDecision.Denied(spot.Spot.Id, SpotRuleDenial.NotOwner);
    }
}
