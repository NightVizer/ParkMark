using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Порядок кандидатов: собственное закрепление, затем зарядные места по метке электромобиля
/// (с меткой — зарядные раньше обычных, без метки — позже), при равенстве — по <see cref="ParkingSpot.Id"/>.
/// </summary>
internal sealed class SpotPriorityRules
{
    /// <summary>Упорядочивает кандидатов от самого предпочтительного.</summary>
    public IReadOnlyList<SpotFacts> Order(User user, IEnumerable<SpotFacts> candidates, Guid? ownBookingId)
    {
        var prefersCharging = user.HasTag(UserTag.ElectricVehicle);

        return candidates
            .OrderByDescending(spot => ownBookingId is not null && spot.HeldBookingId == ownBookingId)
            .ThenByDescending(spot => spot.Spot.SpotTags.Contains(SpotTag.ElectricVehicleCharging) == prefersCharging)
            .ThenBy(spot => spot.Spot.Id)
            .ToList();
    }
}
