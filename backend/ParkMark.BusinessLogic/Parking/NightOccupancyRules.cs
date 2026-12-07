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
    public NightOccupancyDecision OpenNightCheck(SpotFacts facts, DateOnly day, DateTimeOffset midnightUtc)
    {
        ArgumentNullException.ThrowIfNull(facts);

        var spot = facts.Spot;
        // Занятие с полуночи и позже относится к новому парковочному дню: ConfirmNight приняла бы ответ «ещё здесь»
        // только на следующие сутки.
        if (eligibility.OccupantOf(facts) is not { } ownerId
            || spot.OccupiedAt >= midnightUtc
            || spot.NightConfirmedAt >= midnightUtc
            || (spot.Status == SpotStatus.Questioned && spot.QuestionedAt >= midnightUtc))
            return NightOccupancyDecision.NoChange(spot.Id, day);

        return NightOccupancyDecision.MarkAndAsk(spot.Id, ownerId, day, midnightUtc);
    }
}
