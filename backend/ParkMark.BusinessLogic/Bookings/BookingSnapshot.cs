using ParkMark.BusinessLogic.Parking;

namespace ParkMark.BusinessLogic.Bookings;

/// <summary>
/// Согласованный снимок одной парковки на её местный день: места и все действующие брони, ожидающие прибытия.
/// Координация собирает его в той же транзакции, в которой применит решение.
/// </summary>
public sealed class BookingSnapshot
{
    /// <summary>Создаёт снимок; места и ожидающие брони должны относиться к указанной парковке.</summary>
    /// <param name="parkingId">Парковка снимка.</param>
    /// <param name="day">Местный парковочный день.</param>
    /// <param name="midnightUtc">Конец местного дня (полночь парковки) в UTC; после неё ожидающая бронь истекает.</param>
    /// <param name="spots">Места парковки со скрытыми закреплениями.</param>
    /// <param name="waiting">Все действующие брони парковки, ожидающие прибытия.</param>
    public BookingSnapshot(
        Guid parkingId,
        DateOnly day,
        DateTimeOffset midnightUtc,
        IReadOnlyList<SpotFacts> spots,
        IReadOnlyList<WaitingBooking> waiting)
    {
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(parkingId));
        ArgumentNullException.ThrowIfNull(spots);
        ArgumentNullException.ThrowIfNull(waiting);
        if (spots.Any(facts => facts is null || facts.ParkingId != parkingId))
            throw new ArgumentException("Все места должны относиться к парковке снимка.", nameof(spots));
        if (waiting.Any(item => item is null || item.Booking.ParkingId != parkingId))
            throw new ArgumentException("Все ожидающие брони должны относиться к парковке снимка.", nameof(waiting));

        ParkingId = parkingId;
        Day = day;
        MidnightUtc = midnightUtc;
        Spots = spots;
        Waiting = waiting;
    }

    /// <summary>Парковка снимка.</summary>
    public Guid ParkingId { get; }

    /// <summary>Местный парковочный день.</summary>
    public DateOnly Day { get; }

    /// <summary>Конец местного дня в UTC; все сроки брони ограничены им.</summary>
    public DateTimeOffset MidnightUtc { get; }

    /// <summary>Места парковки со скрытыми закреплениями.</summary>
    public IReadOnlyList<SpotFacts> Spots { get; }

    /// <summary>Все действующие брони парковки, ожидающие прибытия, с владельцами.</summary>
    public IReadOnlyList<WaitingBooking> Waiting { get; }
}
