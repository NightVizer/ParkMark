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
        spot.MarkQuestioned(OccupiedAt.AddHours(15));
        return new SpotFacts(ParkingId, spot, heldBookingId);
    }

    /// <summary>Место, созданное закрытым.</summary>
    public static SpotFacts Closed(string number = "A1") =>
        new(ParkingId, new ParkingSpot(number, initialStatus: SpotStatus.Unavailable), heldBookingId: null);

    /// <summary>Свободное место, которое администратор закрыл позже.</summary>
    public static SpotFacts ClosedLater(string number = "A1")
    {
        var spot = new ParkingSpot(number);
        spot.SetActive(false);
        return new SpotFacts(ParkingId, spot, heldBookingId: null);
    }

    /// <summary>Общее место вне учёта.</summary>
    public static SpotFacts Shared(string number = "A1") =>
        new(ParkingId, new ParkingSpot(number, initialStatus: SpotStatus.Mutal), heldBookingId: null);
}
