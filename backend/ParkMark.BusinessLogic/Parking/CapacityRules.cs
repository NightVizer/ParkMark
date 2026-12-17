using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>Реализует <see cref="ICapacityRules"/> через <see cref="SpotEligibilityRules"/>.</summary>
internal sealed class CapacityRules(SpotEligibilityRules eligibility) : ICapacityRules
{
    /// <inheritdoc />
    public int CountCapacity(User user, IReadOnlyList<SpotFacts> spots)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(spots);

        return spots.Count(facts => eligibility.IsUsableBy(user, facts));
    }

    /// <inheritdoc />
    public bool IsUsableBy(User user, SpotFacts spot)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(spot);

        return eligibility.IsUsableBy(user, spot);
    }

    /// <inheritdoc />
    public bool IsFreeCapacity(SpotStatus status, bool isActive) => eligibility.IsFreeCapacity(status, isActive);
}
