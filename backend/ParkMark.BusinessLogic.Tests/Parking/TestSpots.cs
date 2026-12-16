using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Tests.Parking;

/// <summary>Создаёт факты о местах для тестов публичными конструкторами и методами моделей.</summary>
internal static class TestSpots
{
    /// <summary>Парковка, к которой относятся тестовые места.</summary>
    public static readonly Guid ParkingId = Guid.NewGuid();

    /// <summary>Момент занятия мест в тестах; время задаётся явно, без системных часов.</summary>
    public static readonly DateTimeOffset OccupiedAt = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Полночь парковки (UTC) после дня занятия: момент ночной проверки в тестах.</summary>
    public static readonly DateTimeOffset Midnight = new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Парковочный день, который начинается в <see cref="Midnight"/>.</summary>
    public static readonly DateOnly NightDay = new(2026, 12, 8);

    /// <summary>Свободное активное место без закрепления.</summary>
    public static SpotFacts Free(string number = "A1", params SpotTag[] tags) =>
        new(ParkingId, new ParkingSpot(number, tags), heldBookingId: null);

    /// <summary>Свободное активное место, скрыто закреплённое за указанной бронью.</summary>
    public static SpotFacts HeldBy(Guid bookingId, string number = "A1", params SpotTag[] tags) =>
        new(ParkingId, new ParkingSpot(number, tags), bookingId);

    /// <summary>Место, занятое другим сотрудником; закрепление брони может остаться до перераспределения.</summary>
    public static SpotFacts Occupied(string number = "A1", Guid? heldBookingId = null)
    {
        var spot = new ParkingSpot(number);
        spot.Occupy(Guid.NewGuid(), OccupiedAt, []);
        return new SpotFacts(ParkingId, spot, heldBookingId);
    }

    /// <summary>Занятое место, помеченное «под вопросом» ночной проверкой.</summary>
    public static SpotFacts Questioned(string number = "A1", Guid? heldBookingId = null)
    {
        var spot = new ParkingSpot(number);
        spot.Occupy(Guid.NewGuid(), OccupiedAt, []);
        spot.MarkQuestioned(Midnight);
        return new SpotFacts(ParkingId, spot, heldBookingId);
    }

    /// <summary>Место, занятое указанным пользователем.</summary>
    public static SpotFacts OccupiedBy(Guid userId, string number = "A1")
    {
        var spot = new ParkingSpot(number);
        spot.Occupy(userId, OccupiedAt, []);
        return new SpotFacts(ParkingId, spot, heldBookingId: null);
    }

    /// <summary>Место, занятое указанным пользователем по назначенной брони.</summary>
    public static SpotFacts AssignedTo(Guid userId, Guid bookingId, string number = "A1")
    {
        var spot = new ParkingSpot(number);
        spot.Occupy(userId, OccupiedAt, []);
        return new SpotFacts(ParkingId, spot, heldBookingId: null, assignedBookingId: bookingId);
    }

    /// <summary>Место, занятое указанным пользователем и помеченное «под вопросом» ночной проверкой.</summary>
    public static SpotFacts QuestionedFor(Guid userId, string number = "A1") => QuestionedFor(userId, OccupiedAt, number);

    /// <summary>
    /// Место, занятое указанным пользователем в момент <paramref name="occupiedAt"/> и помеченное «под вопросом» ночной
    /// проверкой в <see cref="Midnight"/>.
    /// </summary>
    public static SpotFacts QuestionedFor(Guid userId, DateTimeOffset occupiedAt, string number = "A1")
    {
        var spot = new ParkingSpot(number);
        spot.Occupy(userId, occupiedAt, []);
        spot.MarkQuestioned(Midnight);
        return new SpotFacts(ParkingId, spot, heldBookingId: null);
    }

    /// <summary>Место, занятое указанным пользователем в момент <paramref name="occupiedAt"/>.</summary>
    public static SpotFacts OccupiedByAt(Guid userId, DateTimeOffset occupiedAt, string number = "A1")
    {
        var spot = new ParkingSpot(number);
        spot.Occupy(userId, occupiedAt, []);
        return new SpotFacts(ParkingId, spot, heldBookingId: null);
    }

    /// <summary>
    /// Место, занятое указанным пользователем, спрошенное ночной проверкой в <see cref="Midnight"/> и подтверждённое
    /// ответом «ещё здесь» в момент <paramref name="confirmedAt"/>.
    /// </summary>
    public static SpotFacts NightConfirmedFor(Guid userId, DateTimeOffset confirmedAt, string number = "A1")
    {
        var spot = new ParkingSpot(number);
        spot.Occupy(userId, OccupiedAt, []);
        spot.MarkQuestioned(Midnight);
        spot.ConfirmNight(confirmedAt, new Models.Entity.Parking("Парковка", "UTC", "Запасной адрес"));
        return new SpotFacts(ParkingId, spot, heldBookingId: null);
    }

    /// <summary>Место, занятое указанным пользователем, которое администратор закрыл, не освобождая.</summary>
    public static SpotFacts ClosedWhileOccupiedBy(Guid userId, string number = "A1")
    {
        var spot = new ParkingSpot(number);
        spot.Occupy(userId, OccupiedAt, []);
        spot.SetActive(false);
        return new SpotFacts(ParkingId, spot, heldBookingId: null);
    }

    /// <summary>Место, созданное закрытым.</summary>
    public static SpotFacts Closed(string number = "A1") =>
        new(ParkingId, new ParkingSpot(number, initialStatus: SpotStatus.Unavailable), heldBookingId: null);

    /// <summary>
    /// Свободное место, которое администратор закрыл позже; закрепление брони может остаться до перераспределения.
    /// </summary>
    public static SpotFacts ClosedLater(string number = "A1", Guid? heldBookingId = null)
    {
        var spot = new ParkingSpot(number);
        spot.SetActive(false);
        return new SpotFacts(ParkingId, spot, heldBookingId);
    }

    /// <summary>
    /// Создаёт место фабрикой, пока его идентификатор не окажется меньше, чем у <paramref name="preferred"/>:
    /// при равном приоритете такое место выиграло бы по идентификатору, поэтому выбор <paramref name="preferred"/>
    /// доказывает именно приоритет, а не случайный порядок идентификаторов.
    /// </summary>
    public static SpotFacts WithLowerIdThan(SpotFacts preferred, Func<SpotFacts> create)
    {
        var rival = create();
        while (rival.Spot.Id.CompareTo(preferred.Spot.Id) >= 0)
            rival = create();
        return rival;
    }

    /// <summary>Общее место вне учёта.</summary>
    public static SpotFacts Shared(string number = "A1") =>
        new(ParkingId, new ParkingSpot(number, initialStatus: SpotStatus.Mutual), heldBookingId: null);
}
