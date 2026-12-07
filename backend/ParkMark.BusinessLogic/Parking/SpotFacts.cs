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
    public SpotFacts(Guid parkingId, ParkingSpot spot, Guid? heldBookingId)
    {
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(parkingId));
        ArgumentNullException.ThrowIfNull(spot);
        if (heldBookingId == Guid.Empty)
            throw new ArgumentException("Закрепление должно ссылаться на бронь.", nameof(heldBookingId));

        ParkingId = parkingId;
        Spot = spot;
        HeldBookingId = heldBookingId;
    }

    /// <summary>Парковка, к которой относится место.</summary>
    public Guid ParkingId { get; }

    /// <summary>Место; правила его только читают.</summary>
    public ParkingSpot Spot { get; }

    /// <summary>Бронь, за которой место скрыто закреплено; видна только серверу.</summary>
    public Guid? HeldBookingId { get; }
}
