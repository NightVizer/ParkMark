using ParkMark.Models;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Реализует <see cref="INightCheckRules"/>. В местную полночь занятое место получает статус «под вопросом», владельцу
/// задаётся вопрос. Без ответа отметка сохраняется и после смены дня, а в следующую полночь вопрос задаётся снова.
/// Ответ владельца — <see cref="OccupancyReplyRules"/>.
/// </summary>
internal sealed class NightOccupancyRules(SpotEligibilityRules eligibility) : INightCheckRules
{
    /// <inheritdoc />
    public NightOccupancyDecision OpenNightCheck(SpotFacts spot, DateOnly day, DateTimeOffset midnightUtc)
    {
        ArgumentNullException.ThrowIfNull(spot);

        var place = spot.Spot;
        if (eligibility.OccupantOf(spot) is not { } ownerId
            || place.OccupiedAt > midnightUtc
            || place.NightConfirmedAt >= midnightUtc
            || (place.Status == SpotStatus.Questioned && place.QuestionedAt >= midnightUtc))
            return NightOccupancyDecision.NoChange(place.Id, day);

        return NightOccupancyDecision.MarkAndAsk(place.Id, ownerId, day, midnightUtc);
    }
}
