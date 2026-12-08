using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Bookings;

/// <summary>
/// Реализует <see cref="IBookingSpotChangeRules"/>: выбирает шаги <see cref="VirtualQueueRules"/> по поводу и собирает
/// их в единый <see cref="RebalancePlan"/>. <see cref="RebalanceTrigger.ManualOccupy"/> — отмена без вместимости, затем
/// замена вытесненных; <see cref="RebalanceTrigger.SpotStateChanged"/> — то же, затем продвижение очереди;
/// <see cref="RebalanceTrigger.HoldReleased"/> — только продвижение очереди. Отмена идёт первой: вытесненная бронь,
/// у владельца которой N = 0, отменяется, а не уходит в очередь.
/// </summary>
internal sealed class BookingSpotChangeRules(VirtualQueueRules queue) : IBookingSpotChangeRules
{
    /// <inheritdoc />
    public IReadOnlyList<BookingDecision> Rebalance(
        BookingSnapshot state,
        IReadOnlySet<Guid> displacedBookingIds,
        RebalanceTrigger trigger,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(displacedBookingIds);
        if (now >= state.MidnightUtc)
            throw new ArgumentOutOfRangeException(nameof(now), "Снимок относится к уже окончившемуся дню парковки.");
        if (!Enum.IsDefined(trigger))
            throw new ArgumentOutOfRangeException(nameof(trigger), trigger, "Неизвестный повод перераспределения.");
        if (trigger == RebalanceTrigger.HoldReleased && displacedBookingIds.Count > 0)
            throw new ArgumentException("Отмена или истечение брони не вытесняет закреплений.", nameof(displacedBookingIds));
        if (!displacedBookingIds.All(id => state.Waiting.Any(waiting => waiting.Booking.Id == id)))
            throw new ArgumentException("Вытесненная бронь должна ожидать прибытия в снимке.", nameof(displacedBookingIds));

        var plan = new RebalancePlan();
        if (trigger != RebalanceTrigger.HoldReleased)
        {
            queue.CancelWithoutCapacity(state, plan);
            queue.ReplaceDisplaced(state, displacedBookingIds, plan);
        }

        if (trigger != RebalanceTrigger.ManualOccupy)
            queue.PromoteQueue(state, plan);

        return plan.ToList();
    }

    /// <inheritdoc />
    public BookingDecision OnSpotReleased(Booking booking)
    {
        ArgumentNullException.ThrowIfNull(booking);

        return booking.Status == BookingStatus.Assigned
            ? BookingDecision.Complete(booking.Id)
            : BookingDecision.NoChange(booking.Id);
    }
}
