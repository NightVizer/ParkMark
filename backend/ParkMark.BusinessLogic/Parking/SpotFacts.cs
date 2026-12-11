using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Факты о месте на том же снимке, что и остальные входные данные. Физическое состояние задаёт <see cref="Spot"/>;
/// версия занятия — <see cref="ParkingSpot.OccupiedAt"/>.
/// </summary>
public sealed class SpotFacts
{
    /// <summary>Создаёт факты о месте парковки и его скрытом закреплении.</summary>
    /// <param name="parkingId">Парковка, к которой относится место.</param>
    /// <param name="spot">Место; правила его только читают.</param>
    /// <param name="heldBookingId">Бронь, за которой место скрыто закреплено до прибытия, если она есть.</param>
    /// <param name="assignedBookingId">Назначенная бронь, по которой место занято, если она есть.</param>
    public SpotFacts(Guid parkingId, ParkingSpot spot, Guid? heldBookingId, Guid? assignedBookingId = null)
    {
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(parkingId));
        ArgumentNullException.ThrowIfNull(spot);
        if (heldBookingId == Guid.Empty)
            throw new ArgumentException("Закрепление должно ссылаться на бронь.", nameof(heldBookingId));
        if (assignedBookingId == Guid.Empty)
            throw new ArgumentException("Назначение должно ссылаться на бронь.", nameof(assignedBookingId));

        ParkingId = parkingId;
        Spot = spot;
        HeldBookingId = heldBookingId;
        AssignedBookingId = assignedBookingId;
    }

    /// <summary>Парковка, к которой относится место.</summary>
    public Guid ParkingId { get; }

    /// <summary>Место; правила его только читают.</summary>
    public ParkingSpot Spot { get; }

    /// <summary>Бронь, за которой место скрыто закреплено; видна только серверу.</summary>
    public Guid? HeldBookingId { get; }

    /// <summary>
    /// Назначенная бронь, по которой место занято; видна только серверу. Освобождение такого места завершает бронь.
    /// </summary>
    public Guid? AssignedBookingId { get; }
}
