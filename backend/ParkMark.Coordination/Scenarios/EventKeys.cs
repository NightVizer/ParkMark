using ParkMark.BusinessLogic.Bookings;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Ключи событий для правил истории и уведомлений: одно событие — один ключ.</summary>
internal static class EventKeys
{
    /// <summary>«Занял» или «Освободить» — онлайн или офлайн — по сохранённой отметке.</summary>
    public static string Occupancy(Guid occupancyEventId) => $"occupancy:{occupancyEventId:N}";

    /// <summary>
    /// Исход брони на стадии <paramref name="stage"/>: срок задания стадии или время команды. Один и тот же исход
    /// одной стадии — по сроку или перед командой — даёт один ключ.
    /// </summary>
    public static string Booking(Guid bookingId, BookingRuleOutcome outcome, DateTimeOffset stage) =>
        $"booking:{bookingId:N}:{outcome}:{stage.UtcTicks}";

    /// <summary>Отказ в создании брони: брони нет, поэтому ключ — сотрудник и время запроса.</summary>
    public static string BookingRefusal(Guid userId, DateTimeOffset at) => $"booking-refusal:{userId:N}:{at.UtcTicks}";
}
