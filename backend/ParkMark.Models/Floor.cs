using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace ParkMark.Models;

public class Floor
{
    private Guid Id { get; }

    private Guid ParkingId { get; }

    private string Number { get; set; }

    private HashSet<ParkingSpot> Spots { get; }

    /// <summary>Создаёт этаж указанной парковки и привязывает переданные места к этому этажу.</summary>
    public Floor(Guid parkingId, string number, IEnumerable<ParkingSpot>? spots = null)
    {
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(parkingId));

        Id = Guid.NewGuid();
        ParkingId = parkingId;
        Rename(number);
        Spots = spots is null ? new HashSet<ParkingSpot>() : new HashSet<ParkingSpot>(spots);
        if (Spots.Any(spot => spot is null || !spot.CanBelongToFloor(Id)))
            throw new ArgumentException("Набор должен содержать места, доступные для этого этажа.", nameof(spots));

        foreach (var spot in Spots)
            spot.AssignToFloor(Id);
    }

    /// <summary>Проверяет, принадлежит ли этаж парковке с указанным идентификатором.</summary>
    internal bool BelongsToParking(Guid parkingId) => ParkingId == parkingId;

    /// <summary>Устанавливает новый непустой номер этажа.</summary>
    [MemberNotNull(nameof(Number))]
    public void Rename(string number)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        Number = number;
    }

    /// <summary>Возвращает снимок набора парковочных мест этажа.</summary>
    public IEnumerable<ParkingSpot> GetSpots()
    {
        return Spots.ToImmutableHashSet<ParkingSpot>();
    }
}
