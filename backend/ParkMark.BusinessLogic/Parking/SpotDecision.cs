namespace ParkMark.BusinessLogic.Parking;

/// <summary>Исход ручного действия с местом.</summary>
public enum SpotRuleOutcome
{
    /// <summary>Место нужно занять.</summary>
    Occupy,

    /// <summary>Место нужно освободить.</summary>
    Release,

    /// <summary>Действие выполнить нельзя.</summary>
    Denied
}

/// <summary>Причина отказа в действии с местом.</summary>
public enum SpotRuleDenial
{
    /// <summary>Место не входит во вместимость: занято, «под вопросом», закрыто или общее.</summary>
    Unavailable,

    /// <summary>У пользователя нет метки, которую требует место.</summary>
    MissingTag,

    /// <summary>Сотрудник уже занимает место; действующая бронь занятию не мешает.</summary>
    AlreadyOccupying,

    /// <summary>Место занято не этим пользователем или не занято вовсе; на вопрос отвечает не его адресат.</summary>
    NotOwner,

    /// <summary>
    /// Действие администратора недопустимо: нет причины, вид действия не подходит методу или переход невозможен
    /// в текущем состоянии места.
    /// </summary>
    InvalidAction,

    /// <summary>Ответ не на тот вопрос: вид вопроса не подходит ответу (ночной вопрос или вопрос администратора).</summary>
    WrongTarget
}

/// <summary>Решение о ручном действии с местом; причина отказа задана только при отказе.</summary>
public sealed class SpotDecision
{
    private SpotDecision(
        SpotRuleOutcome outcome,
        Guid spotId,
        Guid? displacedBookingId,
        Guid? cancelledBookingId,
        SpotRuleDenial? denial)
    {
        Outcome = outcome;
        SpotId = spotId;
        DisplacedBookingId = displacedBookingId;
        CancelledBookingId = cancelledBookingId;
        Denial = denial;
    }

    /// <summary>Исход решения.</summary>
    public SpotRuleOutcome Outcome { get; }

    /// <summary>Место, о котором принято решение.</summary>
    public Guid SpotId { get; }

    /// <summary>
    /// Чужая бронь, скрытое закрепление которой снимает занятие; задана только для <see cref="SpotRuleOutcome.Occupy"/>.
    /// Используется только на сервере: координация передаёт её в перераспределение броней.
    /// </summary>
    public Guid? DisplacedBookingId { get; }

    /// <summary>
    /// Собственная действующая бронь сотрудника, которую отменяет его ручное занятие; задана только для
    /// <see cref="SpotRuleOutcome.Occupy"/>. Сотрудник с бронью может вместо «Я приехал» занять любое подходящее место —
    /// это обычное ручное занятие, а бронь отменяется (решение пользователя 2026-12-07).
    /// </summary>
    public Guid? CancelledBookingId { get; }

    /// <summary>Причина отказа; задана только для <see cref="SpotRuleOutcome.Denied"/>.</summary>
    public SpotRuleDenial? Denial { get; }

    /// <summary>
    /// Применение решения уменьшает вместимость: место выходит из свободных. Так бывает только при занятии; тогда
    /// координация перераспределяет брони и отменяет брони владельцев с N = 0.
    /// </summary>
    public bool ReducesCapacity => Outcome == SpotRuleOutcome.Occupy;

    /// <summary>
    /// Место нужно занять; <paramref name="displacedBookingId"/> — чужая бронь, чьё закрепление вытесняется,
    /// <paramref name="cancelledBookingId"/> — собственная бронь сотрудника, которую занятие отменяет.
    /// </summary>
    public static SpotDecision Occupy(Guid spotId, Guid? displacedBookingId, Guid? cancelledBookingId) =>
        new(SpotRuleOutcome.Occupy, spotId, displacedBookingId, cancelledBookingId, null);

    /// <summary>Место нужно освободить.</summary>
    public static SpotDecision Release(Guid spotId) => new(SpotRuleOutcome.Release, spotId, null, null, null);

    /// <summary>Действие с местом выполнить нельзя по указанной причине.</summary>
    public static SpotDecision Denied(Guid spotId, SpotRuleDenial denial) =>
        new(SpotRuleOutcome.Denied, spotId, null, null, denial);
}
