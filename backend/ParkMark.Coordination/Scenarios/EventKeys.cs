namespace ParkMark.Coordination.Scenarios;

/// <summary>Ключи событий для правил истории и уведомлений: одно событие — один ключ.</summary>
internal static class EventKeys
{
    /// <summary>«Занял» или «Освободить» — онлайн или офлайн — по сохранённой отметке.</summary>
    public static string Occupancy(Guid occupancyEventId) => $"occupancy:{occupancyEventId:N}";
}
