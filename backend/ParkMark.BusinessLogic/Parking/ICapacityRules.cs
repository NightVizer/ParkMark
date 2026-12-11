using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Внешний контракт вместимости — единственное определение «место входит во вместимость» для брони, карты и аналитики.
/// Скрытое закрепление брони место из вместимости не исключает.
/// </summary>
public interface ICapacityRules
{
    /// <summary>Личная вместимость N: число активных свободных мест, допустимых по меткам пользователя.</summary>
    int CountCapacity(User user, IReadOnlyList<SpotFacts> spots);

    /// <summary>Входит ли место во вместимость без учёта меток пользователя: активное и свободное.</summary>
    bool IsFreeCapacity(SpotStatus status, bool isActive);
}
