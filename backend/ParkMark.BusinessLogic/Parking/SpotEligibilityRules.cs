using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Допустимость места. Допуск по меткам и физическую доступность определяет только
/// <see cref="ParkingSpot.IsAvailableFor"/>; правило добавляет закрепление. Скрытое закрепление брони входит в N.
/// </summary>
internal sealed class SpotEligibilityRules
{
    /// <summary>Единственное определение свободной вместимости без учёта меток: активное и свободное место.</summary>
    public bool IsFreeCapacity(SpotStatus status, bool isActive) => isActive && status == SpotStatus.Free;

    /// <summary>Место входит во вместимость и допустимо по меткам пользователя; закрепление не учитывается.</summary>
    public bool IsUsableBy(User user, SpotFacts spot) =>
        spot.Spot.IsAvailableFor(user.Tags) && IsFreeCapacity(spot.Spot.Status, spot.Spot.IsActive);

    /// <summary>Место подходит пользователю и не закреплено за другой бронью.</summary>
    public bool IsCandidate(User user, SpotFacts spot, Guid? ownBookingId) =>
        IsUsableBy(user, spot) && (spot.HeldBookingId is null || spot.HeldBookingId == ownBookingId);
}
