using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Bookings;

/// <summary>
/// Сроки ожидания брони. Первый срок — <c>min(начало + 1 ч, полночь)</c>; окно ответа начинается в первый срок
/// и закрывается через 10 минут либо в полночь; продление — <c>min(ответ + 1 ч, полночь)</c>, один раз.
/// Границы правые открытые: в момент окончания срок уже наступил.
/// </summary>
internal sealed class BookingLifetimeRules
{
    private static readonly TimeSpan InitialWait = TimeSpan.FromHours(1);
    private static readonly TimeSpan ReplyWindow = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Extension = TimeSpan.FromHours(1);

    /// <summary>Срок первого часа, ограниченный полуночью.</summary>
    public DateTimeOffset FirstDeadline(DateTimeOffset startedAt, DateTimeOffset midnight) =>
        Min(startedAt + InitialWait, midnight);

    /// <summary>Срок продления от момента ответа, ограниченный полуночью.</summary>
    public DateTimeOffset ExtendedDeadline(DateTimeOffset repliedAt, DateTimeOffset midnight) =>
        Min(repliedAt + Extension, midnight);

    /// <summary>
    /// Переход по сроку для ожидающей брони на момент <paramref name="now"/>: предложение продления, истечение или
    /// <c>null</c>, если актуальный срок <paramref name="dueAt"/> ещё не наступил. В полночь бронь истекает всегда;
    /// таймер, опоздавший до конца окна ответа, сразу даёт истечение.
    /// </summary>
    public BookingDecision? DueTransition(Booking booking, DateTimeOffset dueAt, DateTimeOffset midnight, DateTimeOffset now)
    {
        if (now >= midnight)
            return BookingDecision.Expire(booking.Id);
        if (now < dueAt)
            return null;
        if (booking.Status != BookingStatus.Active || booking.WasExtended)
            return BookingDecision.Expire(booking.Id);

        var windowEnd = Min(dueAt + ReplyWindow, midnight);
        return now >= windowEnd
            ? BookingDecision.Expire(booking.Id)
            : BookingDecision.OfferExtension(booking.Id, windowEnd);
    }

    private static DateTimeOffset Min(DateTimeOffset left, DateTimeOffset right) => left <= right ? left : right;
}
