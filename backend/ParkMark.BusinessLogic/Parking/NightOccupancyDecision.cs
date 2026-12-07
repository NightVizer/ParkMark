namespace ParkMark.BusinessLogic.Parking;

/// <summary>Исход ночной проверки или ответа владельца на ночной вопрос.</summary>
public enum NightOccupancyOutcome
{
    /// <summary>Место нужно пометить «под вопросом» и задать владельцу ночной вопрос.</summary>
    MarkAndAsk,

    /// <summary>Владелец ещё на месте: занятие подтверждается на следующий день, отметка «под вопросом» снимается.</summary>
    Confirm,

    /// <summary>Владелец уехал: место нужно освободить.</summary>
    Release,

    /// <summary>Состояние не меняется: место не занято, проверка повторная или ответ касается другого занятия.</summary>
    NoChange,

    /// <summary>Ответ не принят: отвечает не владелец или ответ не на тот вопрос.</summary>
    Denied
}

/// <summary>
/// Решение ночной проверки (<see cref="INightCheckRules"/>) или ответа на ночной вопрос
/// (<see cref="IOccupancyReplyRules.ResolveNightReply"/>). Координация применяет его на том же снимке:
/// <c>ParkingSpot.MarkQuestioned</c>, <c>ParkingSpot.ConfirmNight</c>, <c>ParkingSpot.Release</c> от имени владельца.
/// </summary>
public sealed class NightOccupancyDecision
{
    private NightOccupancyDecision(
        NightOccupancyOutcome outcome,
        Guid spotId,
        DateOnly parkingDay,
        Guid? ownerId = null,
        DateTimeOffset? questionAt = null,
        SpotRuleDenial? denial = null)
    {
        Outcome = outcome;
        SpotId = spotId;
        ParkingDay = parkingDay;
        OwnerId = ownerId;
        QuestionAt = questionAt;
        Denial = denial;
    }

    /// <summary>Исход решения.</summary>
    public NightOccupancyOutcome Outcome { get; }

    /// <summary>Место, о котором принято решение.</summary>
    public Guid SpotId { get; }

    /// <summary>
    /// Владелец занятия: кому адресован вопрос (<see cref="NightOccupancyOutcome.MarkAndAsk"/>), чьё занятие
    /// подтверждено или снято (<see cref="NightOccupancyOutcome.Confirm"/>, <see cref="NightOccupancyOutcome.Release"/>).
    /// Для остальных исходов — <c>null</c>.
    /// </summary>
    public Guid? OwnerId { get; }

    /// <summary>Парковочный день проверки или вопроса, на который дан ответ.</summary>
    public DateOnly ParkingDay { get; }

    /// <summary>Момент вопроса — полночь парковки; задан только для <see cref="NightOccupancyOutcome.MarkAndAsk"/>.</summary>
    public DateTimeOffset? QuestionAt { get; }

    /// <summary>
    /// Причина отказа; задана только для <see cref="NightOccupancyOutcome.Denied"/>: <see cref="SpotRuleDenial.NotOwner"/>
    /// или <see cref="SpotRuleDenial.WrongTarget"/>.
    /// </summary>
    public SpotRuleDenial? Denial { get; }

    /// <summary>Место пометить «под вопросом» и задать владельцу вопрос в момент <paramref name="questionAt"/>.</summary>
    public static NightOccupancyDecision MarkAndAsk(Guid spotId, Guid ownerId, DateOnly parkingDay, DateTimeOffset questionAt) =>
        new(NightOccupancyOutcome.MarkAndAsk, spotId, parkingDay, ownerId, questionAt);

    /// <summary>Занятие владельца подтвердить.</summary>
    public static NightOccupancyDecision Confirm(Guid spotId, Guid ownerId, DateOnly parkingDay) =>
        new(NightOccupancyOutcome.Confirm, spotId, parkingDay, ownerId);

    /// <summary>Место владельца освободить.</summary>
    public static NightOccupancyDecision Release(Guid spotId, Guid ownerId, DateOnly parkingDay) =>
        new(NightOccupancyOutcome.Release, spotId, parkingDay, ownerId);

    /// <summary>Состояние не меняется.</summary>
    public static NightOccupancyDecision NoChange(Guid spotId, DateOnly parkingDay) =>
        new(NightOccupancyOutcome.NoChange, spotId, parkingDay);

    /// <summary>Ответ не принят по указанной причине.</summary>
    public static NightOccupancyDecision Denied(Guid spotId, DateOnly parkingDay, SpotRuleDenial denial) =>
        new(NightOccupancyOutcome.Denied, spotId, parkingDay, denial: denial);
}
