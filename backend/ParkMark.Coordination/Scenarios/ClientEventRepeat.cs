using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Повтор отметки по идентификатору клиентского события: «Занял», «Освободить» и офлайн-действия.</summary>
internal static class ClientEventRepeat
{
    /// <summary>
    /// Сохранённая отметка — это то же действие: тот же пользователь, место и вид. Иначе идентификатор чужой, и повтор
    /// отклоняется с <c>validation_failed</c>.
    /// </summary>
    public static bool IsSameAction(OccupancyEvent stored, Guid userId, Guid spotId, OccupancyStatus action)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return stored.UserId == userId && stored.SpotId == spotId && stored.Status == action;
    }
}
