using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Реализует <see cref="ISpotSelectionRules"/>: отбирает кандидатов через <see cref="SpotEligibilityRules.IsCandidate"/>,
/// упорядочивает <see cref="SpotPriorityRules.Order"/> и берёт первого.
/// </summary>
internal sealed class SpotSelectionRules(SpotEligibilityRules eligibility, SpotPriorityRules priority)
    : ISpotSelectionRules
{
    /// <inheritdoc />
    public SpotSelection PickSpot(User user, IReadOnlyList<SpotFacts> spots, Guid? ownBookingId)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(spots);

        var candidates = spots.Where(facts => eligibility.IsCandidate(user, facts, ownBookingId)).ToList();
        var best = priority.Order(user, candidates, ownBookingId).FirstOrDefault();

        return best is null ? SpotSelection.NoCandidate : SpotSelection.Selected(best.Spot.Id);
    }
}
