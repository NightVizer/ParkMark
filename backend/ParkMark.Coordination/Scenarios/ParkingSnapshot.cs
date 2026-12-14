using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Согласованное состояние парковки MVP для одного сценария: этажи и места, ожидающие и назначенные брони. Выводы
/// пересчитываются из сущностей при каждом вызове, поэтому видят изменения, уже применённые сценарием.
/// </summary>
internal sealed class ParkingSnapshot(Parking parking, IReadOnlyList<Booking> bookings)
{
    /// <summary>Парковка с этажами и местами.</summary>
    public Parking Parking { get; } = parking;

    /// <summary>Все места парковки.</summary>
    public IReadOnlyList<ParkingSpot> Spots { get; } = parking.Floors.SelectMany(floor => floor.Spots).ToArray();

    /// <summary>Брони парковки, на момент чтения ожидавшие прибытия или назначенные.</summary>
    public IReadOnlyList<Booking> Bookings { get; } = bookings;

    /// <summary>
    /// Активное состояние пользователя: действующая бронь (ждёт прибытия, ждёт ответа о продлении или назначена) и
    /// место, где он указан занявшим, в том числе «под вопросом».
    /// </summary>
    public ActorState Actor(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var activeBooking = Bookings.FirstOrDefault(booking => booking.UserId == user.Id
            && booking.Status is BookingStatus.Active or BookingStatus.ExtensionOffered or BookingStatus.Assigned);
        var occupiedSpot = Spots.FirstOrDefault(spot => spot.OccupantUserId == user.Id
            && spot.Status is SpotStatus.Occupied or SpotStatus.Questioned);
        return new ActorState(user, activeBooking?.Id, occupiedSpot?.Id);
    }
}
