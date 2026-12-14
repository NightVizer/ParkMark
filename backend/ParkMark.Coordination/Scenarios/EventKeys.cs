using ParkMark.BusinessLogic.Bookings;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Ключи событий для правил истории и уведомлений: одно событие — один ключ.</summary>
internal static class EventKeys
{
    /// <summary>«Занял» или «Освободить» — онлайн или офлайн — по сохранённой отметке.</summary>
    public static string Occupancy(Guid occupancyEventId) => $"occupancy:{occupancyEventId:N}";

    /// <summary>Занятие места при прибытии по брони: прибытие у брони одно.</summary>
    public static string Arrival(Guid bookingId) => $"arrival:{bookingId:N}";

    /// <summary>
    /// Исход брони на стадии, которую задаёт <paramref name="stageAt"/>: срок задания стадии или время команды. Один
    /// и тот же исход одной стадии — по сроку или перед командой — даёт один ключ.
    /// </summary>
    public static string Booking(Guid bookingId, BookingRuleOutcome outcome, DateTimeOffset stageAt) =>
        $"booking:{bookingId:N}:{outcome}:{stageAt.UtcTicks}";

    /// <summary>Отказ без брони: брони нет, поэтому ключ — сотрудник и время запроса.</summary>
    public static string RefusalWithoutBooking(Guid userId, DateTimeOffset at) => $"booking-refusal:{userId:N}:{at.UtcTicks}";

    /// <summary>Действие администратора над одним местом.</summary>
    public static string AdminAction(Guid actionId) => $"admin-action:{actionId:N}";

    /// <summary>Ответ владельца на вопрос администратора: у вопроса ответ один.</summary>
    public static string AdminReply(Guid questionId) => $"admin-reply:{questionId:N}";

    /// <summary>«Освободить все»: своего идентификатора у действия нет, поэтому ключ — проход сценария.</summary>
    public static string ReleaseAll(Guid operationId) => $"release-all:{operationId:N}";
}
