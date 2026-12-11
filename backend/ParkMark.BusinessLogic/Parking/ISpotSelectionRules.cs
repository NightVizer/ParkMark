using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>Внешний контракт выбора места для брони. Подсчёт N — <see cref="ICapacityRules"/>.</summary>
public interface ISpotSelectionRules
{
    /// <summary>
    /// Выбирает собственное скрытое закрепление брони, иначе подходящее незакреплённое место по приоритету,
    /// иначе «кандидата нет». Место, закреплённое за другой бронью, не выбирается. Для новой и виртуальной брони
    /// <paramref name="ownBookingId"/> = <c>null</c>.
    /// </summary>
    SpotSelection PickSpot(User user, IReadOnlyList<SpotFacts> spots, Guid? ownBookingId);
}
