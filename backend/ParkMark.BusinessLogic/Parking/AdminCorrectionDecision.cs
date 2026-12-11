namespace ParkMark.BusinessLogic.Parking;

/// <summary>Исход действия администратора с местом.</summary>
public enum AdminCorrectionOutcome
{
    /// <summary>Место нужно закрыть; занятие, если оно есть, остаётся до освобождения.</summary>
    Close,

    /// <summary>Закрытое место нужно открыть.</summary>
    Reopen,

    /// <summary>Место нужно занять получателем назначения.</summary>
    Assign,

    /// <summary>Владельцу занятия нужно задать вопрос, переставит ли он машину; место остаётся занятым до ответа.</summary>
    AskOwner,

    /// <summary>Место нужно освободить без вопроса владельцу.</summary>
    Release,

    /// <summary>Нужно снять занятия со всех занятых мест парковки из <see cref="AdminCorrectionDecision.SpotIds"/>.</summary>
    ReleaseAll,

    /// <summary>Владелец ответил на вопрос администратора, что машину не переставит; занятие сохраняется.</summary>
    OwnerDeclined,

    /// <summary>Состояние не меняется: ответ касается занятия, которого на месте уже нет.</summary>
    NoChange,

    /// <summary>Действие выполнить нельзя.</summary>
    Denied
}

/// <summary>
/// Решение о действии администратора с местом. Списки не бывают <c>null</c>; причина отказа задана только при отказе.
/// Координация применяет решение на том же снимке: <c>ParkingSpot.SetActive</c>, <c>ParkingSpot.Occupy</c>,
/// <c>ParkingSpot.Release</c> от имени владельца занятия.
/// </summary>
public sealed class AdminCorrectionDecision
{
    private AdminCorrectionDecision(
        AdminCorrectionOutcome outcome,
        IReadOnlyList<Guid> spotIds,
        string? reason,
        SpotRuleDenial? denial = null,
        IReadOnlyList<Guid>? recipientIds = null,
        IReadOnlyList<Guid>? displacedBookingIds = null,
        IReadOnlyList<Guid>? completedBookingIds = null,
        Guid? cancelledBookingId = null,
        Guid? assigneeId = null,
        bool reducesCapacity = false,
        Guid? adminReplyRecipientId = null)
    {
        Outcome = outcome;
        SpotIds = spotIds;
        Reason = reason;
        Denial = denial;
        RecipientIds = recipientIds ?? [];
        DisplacedBookingIds = displacedBookingIds ?? [];
        CompletedBookingIds = completedBookingIds ?? [];
        CancelledBookingId = cancelledBookingId;
        AssigneeId = assigneeId;
        ReducesCapacity = reducesCapacity;
        AdminReplyRecipientId = adminReplyRecipientId;
    }

    /// <summary>Исход решения.</summary>
    public AdminCorrectionOutcome Outcome { get; }

    /// <summary>
    /// Места, о которых принято решение: для действия с одним местом — это место (и при отказе), для
    /// <see cref="AdminCorrectionOutcome.ReleaseAll"/> — все снимаемые занятые места парковки, при отказе — пусто.
    /// </summary>
    public IReadOnlyList<Guid> SpotIds { get; }

    /// <summary>
    /// Чьё занятие затронуто и кого уведомить: владелец при <see cref="AdminCorrectionOutcome.AskOwner"/> (ему вопрос)
    /// и <see cref="AdminCorrectionOutcome.Release"/> (в том числе после ответа «уберу»), каждый, чьё занятие снято, при
    /// <see cref="AdminCorrectionOutcome.ReleaseAll"/>. Для остальных исходов пусто.
    /// </summary>
    public IReadOnlyList<Guid> RecipientIds { get; }

    /// <summary>
    /// Брони, у которых закрытие или назначение сняли скрытое закрепление; используется только на сервере: координация
    /// передаёт их в перераспределение броней. Для остальных исходов пусто.
    /// </summary>
    public IReadOnlyList<Guid> DisplacedBookingIds { get; }

    /// <summary>
    /// Назначенные брони освобождаемых мест при <see cref="AdminCorrectionOutcome.Release"/> и
    /// <see cref="AdminCorrectionOutcome.ReleaseAll"/>. Брони не отменяются: их завершает перераспределение,
    /// как при обычном освобождении места.
    /// </summary>
    public IReadOnlyList<Guid> CompletedBookingIds { get; }

    /// <summary>
    /// Действующая бронь получателя, которую отменяет назначение; задана только для
    /// <see cref="AdminCorrectionOutcome.Assign"/>. Назначение, как и ручное «Занял», мешает только уже занятое
    /// получателем место (решение пользователя 2026-12-07).
    /// </summary>
    public Guid? CancelledBookingId { get; }

    /// <summary>Получатель назначения — сотрудник или сам администратор; задан только для <see cref="AdminCorrectionOutcome.Assign"/>.</summary>
    public Guid? AssigneeId { get; }

    /// <summary>
    /// Причина, указанная администратором; при отказе из-за её отсутствия и для решений по ответу владельца —
    /// <c>null</c> (причина осталась в исходном действии администратора).
    /// </summary>
    public string? Reason { get; }

    /// <summary>
    /// Администратор, задавший вопрос; задан только для решения по ответу владельца — после «уберу»
    /// (<see cref="AdminCorrectionOutcome.Release"/>) и «нет» (<see cref="AdminCorrectionOutcome.OwnerDeclined"/>).
    /// Уведомление ему об ответе пока отложено: в моделях нет такого вида уведомления.
    /// </summary>
    public Guid? AdminReplyRecipientId { get; }

    /// <summary>Причина отказа; задана только для <see cref="AdminCorrectionOutcome.Denied"/>.</summary>
    public SpotRuleDenial? Denial { get; }

    /// <summary>
    /// Применение решения уменьшает вместимость: свободное место закрывается или назначается. Тогда координация
    /// перераспределяет брони и отменяет брони владельцев с N = 0.
    /// </summary>
    public bool ReducesCapacity { get; }

    /// <summary>Место нужно закрыть; <paramref name="displacedBookingIds"/> — брони, чьё закрепление снято.</summary>
    public static AdminCorrectionDecision Close(
        Guid spotId, string reason, IReadOnlyList<Guid> displacedBookingIds, bool reducesCapacity) =>
        new(AdminCorrectionOutcome.Close, [spotId], reason,
            displacedBookingIds: displacedBookingIds, reducesCapacity: reducesCapacity);

    /// <summary>Закрытое место нужно открыть.</summary>
    public static AdminCorrectionDecision Reopen(Guid spotId, string reason) =>
        new(AdminCorrectionOutcome.Reopen, [spotId], reason);

    /// <summary>
    /// Место нужно занять получателем <paramref name="assigneeId"/>; <paramref name="displacedBookingIds"/> — брони,
    /// чьё закрепление снято, <paramref name="cancelledBookingId"/> — бронь получателя, которую назначение отменяет.
    /// </summary>
    public static AdminCorrectionDecision Assign(
        Guid spotId, string reason, Guid assigneeId, IReadOnlyList<Guid> displacedBookingIds, Guid? cancelledBookingId) =>
        new(AdminCorrectionOutcome.Assign, [spotId], reason, displacedBookingIds: displacedBookingIds,
            cancelledBookingId: cancelledBookingId, assigneeId: assigneeId, reducesCapacity: true);

    /// <summary>Владельцу <paramref name="ownerId"/> нужно задать вопрос администратора.</summary>
    public static AdminCorrectionDecision AskOwner(Guid spotId, string reason, Guid ownerId) =>
        new(AdminCorrectionOutcome.AskOwner, [spotId], reason, recipientIds: [ownerId]);

    /// <summary>Место нужно освободить без вопроса; <paramref name="completedBookingIds"/> — назначенная бронь места.</summary>
    public static AdminCorrectionDecision Release(
        Guid spotId, string reason, Guid ownerId, IReadOnlyList<Guid> completedBookingIds) =>
        new(AdminCorrectionOutcome.Release, [spotId], reason, recipientIds: [ownerId],
            completedBookingIds: completedBookingIds);

    /// <summary>Нужно снять занятия с указанных мест; владельцы и назначенные брони — в том же порядке фактов.</summary>
    public static AdminCorrectionDecision ReleaseAll(
        IReadOnlyList<Guid> spotIds, string reason, IReadOnlyList<Guid> recipientIds, IReadOnlyList<Guid> completedBookingIds) =>
        new(AdminCorrectionOutcome.ReleaseAll, spotIds, reason, recipientIds: recipientIds,
            completedBookingIds: completedBookingIds);

    /// <summary>
    /// Владелец ответил «уберу»: место нужно освободить; <paramref name="completedBookingIds"/> — назначенная бронь
    /// места, <paramref name="adminId"/> — администратор, задавший вопрос.
    /// </summary>
    public static AdminCorrectionDecision OwnerWillMove(
        Guid spotId, Guid ownerId, Guid adminId, IReadOnlyList<Guid> completedBookingIds) =>
        new(AdminCorrectionOutcome.Release, [spotId], null, recipientIds: [ownerId],
            completedBookingIds: completedBookingIds, adminReplyRecipientId: adminId);

    /// <summary>Владелец ответил «нет»: занятие сохраняется, ответ адресуется администратору <paramref name="adminId"/>.</summary>
    public static AdminCorrectionDecision OwnerDeclined(Guid spotId, Guid adminId) =>
        new(AdminCorrectionOutcome.OwnerDeclined, [spotId], null, adminReplyRecipientId: adminId);

    /// <summary>Ответ касается другого занятия: состояние не меняется.</summary>
    public static AdminCorrectionDecision NoChange(Guid spotId) =>
        new(AdminCorrectionOutcome.NoChange, [spotId], null);

    /// <summary>Действие выполнить нельзя по указанной причине.</summary>
    public static AdminCorrectionDecision Denied(IReadOnlyList<Guid> spotIds, string? reason, SpotRuleDenial denial) =>
        new(AdminCorrectionOutcome.Denied, spotIds, reason, denial);
}
