using ParkMark.Models;

namespace ParkMark.BusinessLogic.Bookings;

/// <summary>Исход правила жизненного цикла брони.</summary>
public enum BookingRuleOutcome
{
    /// <summary>Бронь принята со скрытым закреплением места.</summary>
    CreateHeld,

    /// <summary>Бронь принята в виртуальную очередь: свободного незакреплённого места нет.</summary>
    CreateVirtual,

    /// <summary>При прибытии брони назначается место, которое нужно занять.</summary>
    Assign,

    /// <summary>
    /// Повтор «Я приехал»: бронь уже назначена или завершена, возвращается сохранённое место без записи, push и истории.
    /// </summary>
    AlreadyAssigned,

    /// <summary>Наступил срок первого часа: брони предлагается продление и открывается окно ответа.</summary>
    OfferExtension,

    /// <summary>Сотрудник продлил бронь в окне ответа.</summary>
    Extend,

    /// <summary>Бронь отменяется до прибытия; причина — в <see cref="BookingDecision.EndReason"/>.</summary>
    Cancel,

    /// <summary>Бронь истекает: срок ожидания прошёл без прибытия или наступила полночь парковки.</summary>
    Expire,

    /// <summary>
    /// Ожидающая бронь получает новое скрытое закрепление при перераспределении: вытесненная — взамен снятого,
    /// виртуальная — освободившееся место. Место видно только серверу.
    /// </summary>
    Rehold,

    /// <summary>
    /// Вытесненная бронь уходит в виртуальную очередь: подходящего незакреплённого места нет. Закрепление снимается,
    /// время создания и срок стадии сохраняются.
    /// </summary>
    MoveToVirtual,

    /// <summary>Место назначенной брони освобождено: бронь завершается — это не отмена.</summary>
    Complete,

    /// <summary>Команду выполнить нельзя; причина — в <see cref="BookingDecision.Rejection"/>.</summary>
    Denied,

    /// <summary>
    /// Владельцу ждущей брони нужно напомнить о сроке <see cref="BookingDecision.NextCheckAt"/>; бронь не меняется.
    /// </summary>
    Remind,

    /// <summary>
    /// Ничего менять не нужно: срок ещё не наступил, бронь уже не ожидает прибытия, команда повторена или время
    /// напоминания ещё не пришло либо уже прошло.
    /// </summary>
    NoChange
}

/// <summary>Причина отказа в команде по брони.</summary>
public enum BookingRejection
{
    /// <summary>У сотрудника уже есть действующая бронь.</summary>
    AlreadyActive,

    /// <summary>Сотрудник уже занимает место.</summary>
    AlreadyOccupying,

    /// <summary>Мест нет: личная вместимость N равна 0 или превышен лимит броней и виртуальной очереди.</summary>
    NoSpots,

    /// <summary>Продление ещё не предложено: бронь не ждёт ответа на предложение продления.</summary>
    ExtensionNotOffered,

    /// <summary>Бронь уже продлевали; продление возможно один раз.</summary>
    ExtensionAlreadyUsed,

    /// <summary>Бронь уже не ожидает прибытия: назначена, завершена, отменена или истекла.</summary>
    InvalidState
}

/// <summary>
/// Решение правила брони. Место задано для <see cref="BookingRuleOutcome.CreateHeld"/> и
/// <see cref="BookingRuleOutcome.Rehold"/> (скрытое закрепление, видно только серверу),
/// <see cref="BookingRuleOutcome.Assign"/> и <see cref="BookingRuleOutcome.AlreadyAssigned"/>;
/// следующий срок — для <see cref="BookingRuleOutcome.CreateHeld"/>, <see cref="BookingRuleOutcome.CreateVirtual"/>,
/// <see cref="BookingRuleOutcome.OfferExtension"/> и <see cref="BookingRuleOutcome.Extend"/>, а у
/// <see cref="BookingRuleOutcome.Remind"/> — срок, о котором напоминают; момент напоминания — для создания и продления;
/// что последует за сроком — только для <see cref="BookingRuleOutcome.Remind"/>; причина окончания — только
/// для <see cref="BookingRuleOutcome.Cancel"/>; причина отказа — только для <see cref="BookingRuleOutcome.Denied"/>.
/// </summary>
public sealed class BookingDecision
{
    private BookingDecision(
        BookingRuleOutcome outcome,
        Guid? bookingId,
        Guid? spotId,
        DateTimeOffset? nextCheckAt,
        BookingRejection? rejection,
        BookingEndReason? endReason,
        bool savesDueOffer = false,
        DateTimeOffset? reminderAt = null,
        bool extensionOfferFollows = false)
    {
        ReminderAt = reminderAt;
        ExtensionOfferFollows = extensionOfferFollows;
        Outcome = outcome;
        BookingId = bookingId;
        SpotId = spotId;
        NextCheckAt = nextCheckAt;
        Rejection = rejection;
        EndReason = endReason;
        SavesDueOffer = savesDueOffer;
    }

    /// <summary>Исход решения.</summary>
    public BookingRuleOutcome Outcome { get; }

    /// <summary>Бронь, о которой принято решение; не задана при создании и отказе в создании — брони ещё нет.</summary>
    public Guid? BookingId { get; }

    /// <summary>Скрытое закрепление новой или перераспределённой брони либо место, назначенное при прибытии.</summary>
    public Guid? SpotId { get; }

    /// <summary>
    /// Срок следующей стадии: по нему координация ставит задание срока брони. У
    /// <see cref="BookingRuleOutcome.Remind"/> — срок текущей стадии, о котором напоминают; задание по нему не
    /// ставится.
    /// </summary>
    public DateTimeOffset? NextCheckAt { get; }

    /// <summary>
    /// Когда напомнить владельцу о сроке <see cref="NextCheckAt"/>: за 15 минут до срока первого часа или срока
    /// продления. Задано только для <see cref="BookingRuleOutcome.CreateHeld"/>,
    /// <see cref="BookingRuleOutcome.CreateVirtual"/> и <see cref="BookingRuleOutcome.Extend"/> и только если до срока
    /// больше 15 минут; по нему координация ставит задание напоминания.
    /// </summary>
    public DateTimeOffset? ReminderAt { get; }

    /// <summary>
    /// Для <see cref="BookingRuleOutcome.Remind"/>: в срок брони предложат продление (срок первого часа раньше
    /// полуночи). Иначе в срок бронь истечёт.
    /// </summary>
    public bool ExtensionOfferFollows { get; }

    /// <summary>Причина отказа.</summary>
    public BookingRejection? Rejection { get; }

    /// <summary>Причина отмены брони.</summary>
    public BookingEndReason? EndReason { get; }

    /// <summary>
    /// Команда по брони (продление, назначение при прибытии, отмена) застала наступившее предложение продления, которое
    /// обработчик срока ещё не сохранил. Координация сначала сохраняет предложение (без уведомления — сотрудник уже
    /// действует), затем применяет решение.
    /// </summary>
    public bool SavesDueOffer { get; }

    /// <summary>Бронь принимается со скрытым закреплением места <paramref name="spotId"/>.</summary>
    public static BookingDecision CreateHeld(
        Guid spotId, DateTimeOffset nextCheckAt, DateTimeOffset? reminderAt = null) =>
        new(BookingRuleOutcome.CreateHeld, null, spotId, nextCheckAt, null, null, reminderAt: reminderAt);

    /// <summary>Бронь принимается в виртуальную очередь.</summary>
    public static BookingDecision CreateVirtual(DateTimeOffset nextCheckAt, DateTimeOffset? reminderAt = null) =>
        new(BookingRuleOutcome.CreateVirtual, null, null, nextCheckAt, null, null, reminderAt: reminderAt);

    /// <summary>При прибытии брони назначается место <paramref name="spotId"/>.</summary>
    public static BookingDecision Assign(Guid bookingId, Guid spotId) =>
        new(BookingRuleOutcome.Assign, bookingId, spotId, null, null, null);

    /// <summary>Бронь уже назначена на место <paramref name="spotId"/>.</summary>
    public static BookingDecision AlreadyAssigned(Guid bookingId, Guid spotId) =>
        new(BookingRuleOutcome.AlreadyAssigned, bookingId, spotId, null, null, null);

    /// <summary>Брони предлагается продление; окно ответа закрывается в <paramref name="nextCheckAt"/>.</summary>
    public static BookingDecision OfferExtension(Guid bookingId, DateTimeOffset nextCheckAt) =>
        new(BookingRuleOutcome.OfferExtension, bookingId, null, nextCheckAt, null, null);

    /// <summary>Бронь продлевается до <paramref name="nextCheckAt"/>.</summary>
    public static BookingDecision Extend(
        Guid bookingId, DateTimeOffset nextCheckAt, DateTimeOffset? reminderAt = null) =>
        new(BookingRuleOutcome.Extend, bookingId, null, nextCheckAt, null, null, reminderAt: reminderAt);

    /// <summary>Бронь отменяется по причине <paramref name="reason"/>.</summary>
    public static BookingDecision Cancel(Guid bookingId, BookingEndReason reason) =>
        new(BookingRuleOutcome.Cancel, bookingId, null, null, null, reason);

    /// <summary>Бронь истекает.</summary>
    public static BookingDecision Expire(Guid bookingId) =>
        new(BookingRuleOutcome.Expire, bookingId, null, null, null, null);

    /// <summary>Ожидающая бронь получает скрытое закрепление места <paramref name="spotId"/>.</summary>
    public static BookingDecision Rehold(Guid bookingId, Guid spotId) =>
        new(BookingRuleOutcome.Rehold, bookingId, spotId, null, null, null);

    /// <summary>Вытесненная бронь уходит в виртуальную очередь.</summary>
    public static BookingDecision MoveToVirtual(Guid bookingId) =>
        new(BookingRuleOutcome.MoveToVirtual, bookingId, null, null, null, null);

    /// <summary>Назначенная бронь завершается: её место освобождено.</summary>
    public static BookingDecision Complete(Guid bookingId) =>
        new(BookingRuleOutcome.Complete, bookingId, null, null, null, null);

    /// <summary>Команду по брони выполнить нельзя; при отказе в создании <paramref name="bookingId"/> = <c>null</c>.</summary>
    public static BookingDecision Denied(Guid? bookingId, BookingRejection rejection) =>
        new(BookingRuleOutcome.Denied, bookingId, null, null, rejection, null);

    /// <summary>
    /// Владельцу брони нужно напомнить о сроке <paramref name="dueAt"/>; <paramref name="extensionOfferFollows"/> —
    /// в срок предложат продление, иначе бронь истечёт.
    /// </summary>
    public static BookingDecision Remind(Guid bookingId, DateTimeOffset dueAt, bool extensionOfferFollows) =>
        new(BookingRuleOutcome.Remind, bookingId, null, dueAt, null, null,
            extensionOfferFollows: extensionOfferFollows);

    /// <summary>Ничего менять не нужно.</summary>
    public static BookingDecision NoChange(Guid bookingId) =>
        new(BookingRuleOutcome.NoChange, bookingId, null, null, null, null);

    /// <summary>То же решение, перед которым нужно сохранить наступившее предложение продления.</summary>
    internal BookingDecision SavingDueOffer() =>
        new(Outcome, BookingId, SpotId, NextCheckAt, Rejection, EndReason,
            savesDueOffer: true, reminderAt: ReminderAt, extensionOfferFollows: ExtensionOfferFollows);
}
