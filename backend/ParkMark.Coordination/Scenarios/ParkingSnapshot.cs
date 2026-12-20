using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Согласованное состояние парковки MVP для одного сценария: этажи и места, ожидающие и назначенные брони, владельцы
/// ожидающих броней. Выводы пересчитываются из сущностей при каждом вызове, поэтому видят изменения, уже применённые
/// сценарием.
/// </summary>
internal sealed class ParkingSnapshot(
    Parking parking,
    IEnumerable<Booking> bookings,
    IReadOnlyDictionary<Guid, User> owners,
    ParkingCalendar calendar)
{
    private readonly List<Booking> _bookings = bookings.ToList();
    private readonly Dictionary<Guid, User> _owners = new(owners);

    /// <summary>Парковка с этажами и местами.</summary>
    public Parking Parking { get; } = parking;

    /// <summary>Все места парковки.</summary>
    public IReadOnlyList<ParkingSpot> Spots { get; } = parking.Floors.SelectMany(floor => floor.Spots).ToArray();

    /// <summary>
    /// Брони парковки, на момент чтения ожидавшие прибытия или назначенные, и брони, созданные сценарием; статус
    /// каждой — текущий.
    /// </summary>
    public IReadOnlyList<Booking> Bookings => _bookings;

    /// <summary>Бронь снимка по идентификатору или <see langword="null"/>.</summary>
    public Booking? FindBooking(Guid bookingId) => _bookings.FirstOrDefault(booking => booking.Id == bookingId);

    /// <summary>Включает в снимок бронь, созданную сценарием, вместе с её владельцем.</summary>
    public void Track(Booking booking, User owner)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(owner);
        if (booking.UserId != owner.Id)
            throw new ArgumentException("Владелец должен совпадать с пользователем брони.", nameof(owner));

        if (FindBooking(booking.Id) is null)
            _bookings.Add(booking);
        _owners[owner.Id] = owner;
    }

    /// <summary>
    /// Снимок для правил брони на местный день момента <paramref name="dayOf"/>: места с закреплениями и брони этого
    /// дня, ожидающие прибытия, с владельцами. Для команды по брони день — день её создания: бронь, пережившая полночь
    /// своего дня, истекает. Брони прошедших дней, чей срок ещё не обработан, в очередь нового дня не попадают (риск
    /// Р3), но их скрытые закрепления остаются в фактах мест до истечения.
    /// </summary>
    public BookingSnapshot BookingState(DateTimeOffset dayOf)
    {
        var day = calendar.LocalDay(Parking, dayOf);
        var waiting = _bookings
            .Where(booking => booking.IsPendingArrival && calendar.LocalDay(Parking, booking.CreatedAt) == day)
            .Select(booking => new WaitingBooking(booking, OwnerOf(booking)))
            .ToArray();
        return new BookingSnapshot(Parking.Id, day, calendar.MidnightUtc(Parking, day), AllFacts(), waiting);
    }

    private User OwnerOf(Booking booking) =>
        booking.UserId is { } userId && _owners.TryGetValue(userId, out var owner)
            ? owner
            : throw new InvalidOperationException($"Владелец ожидающей брони {booking.Id} не прочитан в снимок.");

    /// <summary>Место парковки или <see langword="null"/>, если на этой парковке его нет.</summary>
    public ParkingSpot? FindSpot(Guid spotId) => Spots.FirstOrDefault(spot => spot.Id == spotId);

    /// <summary>Этаж, которому принадлежит место парковки.</summary>
    public Floor FloorOf(ParkingSpot spot) =>
        Parking.Floors.Single(floor => floor.Id == spot.FloorId);

    /// <summary>Ожидающая бронь, которая скрыто держит место, или <see langword="null"/>.</summary>
    public Booking? HeldBy(ParkingSpot spot)
    {
        ArgumentNullException.ThrowIfNull(spot);

        return Bookings.FirstOrDefault(booking => booking.IsPendingArrival && booking.HeldSpotId == spot.Id);
    }

    /// <summary>
    /// Владелец ожидающей брони, прочитанный в снимок, или <see langword="null"/>, если у брони нет владельца.
    /// </summary>
    public User? FindOwner(Booking booking)
    {
        ArgumentNullException.ThrowIfNull(booking);

        return booking.UserId is { } userId ? _owners.GetValueOrDefault(userId) : null;
    }

    /// <summary>
    /// Факты о месте для правил: скрытое закрепление — ожидающая бронь, держащая место; назначенная бронь — бронь,
    /// по которой место занято.
    /// </summary>
    public SpotFacts Facts(ParkingSpot spot)
    {
        ArgumentNullException.ThrowIfNull(spot);

        var held = HeldBy(spot);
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
