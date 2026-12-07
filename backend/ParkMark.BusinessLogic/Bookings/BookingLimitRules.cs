using ParkMark.BusinessLogic.Access;

namespace ParkMark.BusinessLogic.Bookings;

/// <summary>Условия приёма брони: нет активного состояния, вместимость N &gt; 0, личный лимит и размер виртуальной очереди.</summary>
internal sealed class BookingLimitRules
{
    private const int VirtualQueueLimit = 5;

    /// <summary>
    /// Возвращает причину отказа или <c>null</c>, если бронь можно принять.
    /// <paramref name="waitingCount"/> — все действующие предварительные брони парковки за текущий день; их должно быть
    /// меньше персональной N + 5. Без свободного незакреплённого места
    /// (<paramref name="hasCandidate"/> = <c>false</c>) виртуальных броней должно быть меньше 5.
    /// </summary>
    public BookingRejection? Check(ActorState actor, int capacity, int waitingCount, int virtualCount, bool hasCandidate)
    {
        if (actor.ActiveBookingId is not null)
            return BookingRejection.AlreadyActive;
        if (actor.OccupiedSpotId is not null)
            return BookingRejection.AlreadyOccupying;
        if (capacity == 0 || waitingCount >= capacity + VirtualQueueLimit)
            return BookingRejection.NoSpots;
        if (!hasCandidate && virtualCount >= VirtualQueueLimit)
            return BookingRejection.NoSpots;
        return null;
    }
}
