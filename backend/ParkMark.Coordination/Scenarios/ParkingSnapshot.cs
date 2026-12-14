using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Parking;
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

    /// <summary>Место парковки или <see langword="null"/>, если на этой парковке его нет.</summary>
    public ParkingSpot? FindSpot(Guid spotId) => Spots.FirstOrDefault(spot => spot.Id == spotId);

    /// <summary>Этаж, которому принадлежит место парковки.</summary>
    public Floor FloorOf(ParkingSpot spot) =>
        Parking.Floors.Single(floor => floor.Id == spot.FloorId);

    /// <summary>
    /// Факты о месте для правил: скрытое закрепление — ожидающая бронь, держащая место; назначенная бронь — бронь,
    /// по которой место занято.
    /// </summary>
    public SpotFacts Facts(ParkingSpot spot)
    {
        ArgumentNullException.ThrowIfNull(spot);

        var held = Bookings.FirstOrDefault(booking => booking.IsPendingArrival && booking.HeldSpotId == spot.Id);
        var assigned = Bookings.FirstOrDefault(booking =>
            booking.Status == BookingStatus.Assigned && booking.AssignedSpotId == spot.Id);
        return new SpotFacts(Parking.Id, spot, held?.Id, assigned?.Id);
    }

    /// <summary>Факты обо всех местах парковки.</summary>
    public IReadOnlyList<SpotFacts> AllFacts() => Spots.Select(Facts).ToArray();

    /// <summary>
    /// Активное состояние пользователя: действующая бронь (ждёт прибытия, ждёт ответа о продлении или назначена) и
    /// место, где он указан занявшим, в том числе «под вопросом».
    /// </summary>
    public ActorState Actor(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var activeBooking = Bookings.FirstOrDefault(booking => booking.UserId == user.Id
            && (booking.IsPendingArrival || booking.Status == BookingStatus.Assigned));
        return new ActorState(user, activeBooking?.Id, OccupiedBy(user.Id)?.Id);
    }

    /// <summary>Место, которое занимает пользователь, в том числе «под вопросом», или <see langword="null"/>.</summary>
    public ParkingSpot? OccupiedBy(Guid userId) => Spots.FirstOrDefault(spot => OccupantOf(spot) == userId);

    /// <summary>
    /// Кто занимает место, в том числе «под вопросом» или закрытое без освобождения, или <see langword="null"/>.
    /// </summary>
    public static Guid? OccupantOf(ParkingSpot spot) =>
        spot.Status is SpotStatus.Occupied or SpotStatus.Questioned ? spot.OccupantUserId : null;

    /// <summary>Ссылка на место с этажом и текущим статусом.</summary>
    public SpotRefView RefOf(ParkingSpot spot)
    {
        var floor = FloorOf(spot);
        return new SpotRefView(spot.Id, spot.Number, floor.Id, floor.Number, spot.Status);
    }
}
