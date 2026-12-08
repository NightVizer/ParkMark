using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace ParkMark.Models.Entity;

public class Floor
{
    public Guid Id { get; }

    public Guid ParkingId { get; }

    public string Number { get; private set; }

    private readonly List<ParkingSpot> _spots;

    /// <summary>Предоставляет парковочные места этажа для чтения.</summary>
    public IReadOnlyCollection<ParkingSpot> Spots => _spots.AsReadOnly();

    private Floor(Guid id, Guid parkingId, string number)
    {
        Id = id;
        ParkingId = parkingId;
        Number = number;
        _spots = [];
    }

    /// <summary>Создаёт этаж указанной парковки и привязывает переданные места к этому этажу.</summary>
    public Floor(Guid parkingId, string number, IEnumerable<ParkingSpot>? spots = null)
    {
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(parkingId));

        Id = Guid.NewGuid();
        ParkingId = parkingId;
        Rename(number);
        _spots = spots?.Distinct().ToList() ?? [];
        if (_spots.Any(spot => spot is null || !spot.CanBelongToFloor(Id)))
            throw new ArgumentException("Набор должен содержать места, доступные для этого этажа.", nameof(spots));

        foreach (var spot in _spots)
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
        return _spots.ToImmutableHashSet();
    }
}
