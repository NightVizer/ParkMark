using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Порядок кандидатов: собственное закрепление; затем пользователю с меткой инвалидности — места для людей
/// с инвалидностью; затем зарядные места по метке электромобиля (с меткой — зарядные раньше обычных, без метки — позже);
/// при равенстве — по <see cref="ParkingSpot.Id"/>.
/// </summary>
internal sealed class SpotPriorityRules
{
    /// <summary>Упорядочивает кандидатов от самого предпочтительного.</summary>
    public IReadOnlyList<SpotFacts> Order(User user, IReadOnlyList<SpotFacts> candidates, Guid? ownBookingId)
    {
        var prefersDisabilitySpot = user.HasTag(UserTag.Disability);
        var prefersCharging = user.HasTag(UserTag.ElectricVehicle);

        return candidates
            .OrderByDescending(facts => ownBookingId is not null && facts.HeldBookingId == ownBookingId)
            .ThenByDescending(facts => prefersDisabilitySpot && facts.Spot.SpotTags.Contains(SpotTag.Invalid))
            .ThenByDescending(facts => facts.Spot.SpotTags.Contains(SpotTag.ElectricVehicleCharging) == prefersCharging)
            .ThenBy(facts => facts.Spot.Id)
            .ToList();
    }
}
