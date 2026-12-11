using ParkMark.BusinessLogic.Access;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Bookings;

/// <summary>
/// Внешний контракт жизненного цикла брони: создание, прибытие, продление, отмена и срок стадии ожидания.
/// Права и владельца проверяет координация; она же применяет решение и ставит задание срока по
/// <see cref="BookingDecision.NextCheckAt"/>.
/// </summary>
/// <remarks>
/// Сроки: первый — <c>min(создание + 1 ч, полночь)</c>; в первый срок открывается окно ответа на 10 минут (не дальше
/// полуночи); продление — один раз, на <c>min(ответ + 1 ч, полночь)</c>. Границы правые открытые. В полночь парковки
/// ожидающая бронь истекает. <c>dueAt</c> — актуальный срок текущей стадии ожидания: срок первого часа, конец окна
/// ответа или срок продления. Перед командой (прибытие, продление, отмена) на том же снимке сначала применяется переход
/// по сроку: если бронь к этому моменту истекла, решение — <see cref="BookingRuleOutcome.Expire"/>.
/// Если отмена или истечение сняли скрытое закрепление, координация перераспределяет брони с поводом
/// <c>HoldReleased</c>.
/// </remarks>
public interface IBookingRules
{
    /// <summary>
    /// Принимает бронь, если у сотрудника нет действующей брони и занятого места, его вместимость N &gt; 0 и не превышен
    /// лимит: всех действующих предварительных броней парковки меньше персональной N + 5, а без свободного
    /// незакреплённого места — виртуальных броней меньше 5. Иначе «Мест нет».
    /// </summary>
    BookingDecision Create(ActorState actor, BookingSnapshot state, DateTimeOffset now);

    /// <summary>
    /// «Я приехал»: назначает собственное закрепление или подходящее незакреплённое место, а без места отменяет бронь
    /// с причиной «Мест нет». Прибытие доступно и в открытом окне ответа. Повтор для назначенной или уже завершённой
    /// брони возвращает сохранённое назначение.
    /// </summary>
    BookingDecision Arrive(User user, Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now);

    /// <summary>Продлевает бронь, которой предложено продление, пока окно ответа открыто.</summary>
    BookingDecision Extend(Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now);

    /// <summary>
    /// Отменяет ожидающую бронь по желанию сотрудника. Так же координация отменяет бронь, когда сотрудник занял место
    /// через «Занял» или администратор назначил ему место. Повтор для уже окончившейся брони ничего не меняет.
    /// </summary>
    BookingDecision Cancel(Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now);

    /// <summary>
    /// Обрабатывает срок стадии ожидания: в срок первого часа предлагает продление, по окончании окна ответа или срока
    /// продления бронь истекает. Устаревший срок (ещё не наступил) или бронь, которая уже не ожидает прибытия, дают
    /// «без изменений».
    /// </summary>
    BookingDecision OnDeadline(Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now);
}
