using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;

namespace ParkMark.BusinessLogic.Bookings;

/// <summary>
/// Шаги перераспределения броней. Шаг не знает повода: набор и порядок шагов задаёт
/// <see cref="BookingSpotChangeRules"/>. Брони, у которых уже есть итог, и выданные места шаг берёт из
/// <see cref="RebalancePlan"/>, поэтому чужие закрепления и повторная выдача места исключены. Брони обходятся в порядке
/// очереди: по времени создания, затем по идентификатору.
/// </summary>
internal sealed class VirtualQueueRules(ICapacityRules capacity, ISpotSelectionRules spots)
{
    /// <summary>Брони владельцев, у которых N = 0, отменяются «Мест нет».</summary>
    public void CancelWithoutCapacity(BookingSnapshot state, RebalancePlan plan)
    {
        foreach (var waiting in Undecided(state.Waiting, plan))
        {
            if (capacity.CountCapacity(waiting.Owner, state.Spots) == 0)
                plan.Add(BookingDecision.Cancel(waiting.Booking.Id, BookingEndReason.NoSpots));
        }
    }

    /// <summary>
    /// Вытесненная бронь получает новое закрепление; без подходящего незакреплённого места уходит в виртуальную
    /// очередь с прежним временем создания.
    /// </summary>
    public void ReplaceDisplaced(BookingSnapshot state, IReadOnlySet<Guid> displacedBookingIds, RebalancePlan plan)
    {
        var displaced = state.Waiting.Where(waiting => displacedBookingIds.Contains(waiting.Booking.Id));
        foreach (var waiting in Undecided(displaced, plan))
        {
            plan.Add(PickFreeSpot(waiting, state, plan) is { } spotId
                ? BookingDecision.Rehold(waiting.Booking.Id, spotId)
                : BookingDecision.MoveToVirtual(waiting.Booking.Id));
        }
    }

    /// <summary>Свободные незакреплённые места получают подходящие виртуальные брони в порядке очереди.</summary>
    public void PromoteQueue(BookingSnapshot state, RebalancePlan plan)
    {
        var queue = state.Waiting.Where(waiting => waiting.Booking.HeldSpotId is null);
        foreach (var waiting in Undecided(queue, plan))
        {
            if (PickFreeSpot(waiting, state, plan) is { } spotId)
                plan.Add(BookingDecision.Rehold(waiting.Booking.Id, spotId));
        }
    }

    /// <summary>Лучшее для владельца брони незакреплённое место, ещё не выданное в плане.</summary>
    private Guid? PickFreeSpot(WaitingBooking waiting, BookingSnapshot state, RebalancePlan plan)
    {
        var available = state.Spots.Where(facts => !plan.IsTaken(facts.Spot.Id)).ToList();
        var selection = spots.PickSpot(waiting.Owner, available, ownBookingId: null);
        return selection.Outcome == SpotSelectionOutcome.Selected ? selection.SpotId : null;
    }

    /// <summary>Брони без итога в плане в порядке очереди.</summary>
    private static IEnumerable<WaitingBooking> Undecided(IEnumerable<WaitingBooking> bookings, RebalancePlan plan) =>
        bookings
            .OrderBy(waiting => waiting.Booking.CreatedAt)
            .ThenBy(waiting => waiting.Booking.Id)
            .Where(waiting => !plan.HasDecision(waiting.Booking.Id));
}
