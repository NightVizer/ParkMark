using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Закрытие и открытие места. Переход проверяется по <see cref="ParkingSpot.IsActive"/>: закрыть можно открытое место,
/// открыть — закрытое. Закрытие снимает скрытое закрепление брони и уменьшает вместимость, если место в неё входило.
/// </summary>
internal sealed class AdminAvailabilityRules(SpotEligibilityRules eligibility)
{
    /// <summary>Решает закрытие или открытие; причина и вид действия уже проверены фасадом.</summary>
    public AdminCorrectionDecision Plan(AdminAction action, SpotFacts facts)
    {
        var spot = facts.Spot;
        var reason = action.Reason!;

        return action.Action switch
        {
            AdminActionKind.Close when spot.IsActive => AdminCorrectionDecision.Close(
                spot.Id,
                reason,
                facts.HeldBookingId is { } held ? [held] : [],
                reducesCapacity: eligibility.IsFreeCapacity(spot.Status, spot.IsActive)),
            AdminActionKind.Reopen when !spot.IsActive => AdminCorrectionDecision.Reopen(spot.Id, reason),
            _ => AdminCorrectionDecision.Denied([spot.Id], reason, SpotRuleDenial.InvalidAction)
        };
    }
}
