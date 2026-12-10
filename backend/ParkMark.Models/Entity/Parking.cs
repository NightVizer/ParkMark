using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace ParkMark.Models.Entity;

public class Parking
{
    public Guid Id { get; }

    public string Name { get; private set; }

    public string TimeZoneId { get; private set; }

    public string AlternativeAddress { get; private set; }

    private readonly List<Floor> _floors;

    /// <summary>Предоставляет этажи парковки для чтения.</summary>
    public IReadOnlyCollection<Floor> Floors => _floors.AsReadOnly();

    private Parking(Guid id, string name, string timeZoneId, string alternativeAddress)
    {
        Id = id;
        Name = name;
        TimeZoneId = timeZoneId;
        AlternativeAddress = alternativeAddress;
        _floors = [];
    }

    /// <summary>Создаёт парковку, проверяет её данные и принадлежность переданных этажей.</summary>
    public Parking(
        string name,
        string timeZoneId,
        string alternativeAddress,
        IEnumerable<Floor>? floors = null,
        Guid? id = null)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(id));

        Rename(name);
        ChangeTimeZone(timeZoneId);
        ChangeAlternativeAddress(alternativeAddress);
        Id = id ?? Guid.NewGuid();
        _floors = floors?.Distinct().ToList() ?? [];
        if (_floors.Any(floor => floor is null || !floor.BelongsToParking(Id)))
            throw new ArgumentException("Все этажи должны принадлежать этой парковке.", nameof(floors));
    }

    /// <summary>Возвращает идентификатор парковки.</summary>
    public Guid GetId() => Id;

    /// <summary>Возвращает снимок набора этажей парковки.</summary>
    public IReadOnlyCollection<Floor> GetFloors() => _floors.ToImmutableHashSet();

    /// <summary>Добавляет в набор этаж, принадлежащий этой парковке.</summary>
    public void AddFloor(Floor floor)
    {
        ArgumentNullException.ThrowIfNull(floor);
        if (!floor.BelongsToParking(Id))
            throw new ArgumentException("Этаж принадлежит другой парковке.", nameof(floor));

        if (!_floors.Contains(floor))
            _floors.Add(floor);
    }

    /// <summary>Возвращает календарную дату указанного момента в часовом поясе парковки.</summary>
    public DateOnly GetLocalDay(DateTimeOffset utcNow)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        var localTime = TimeZoneInfo.ConvertTime(utcNow, zone);
        return DateOnly.FromDateTime(localTime.DateTime);
    }

    /// <summary>Задаёт новое непустое название парковки.</summary>
    [MemberNotNull(nameof(Name))]
    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>Проверяет и сохраняет системный идентификатор часового пояса парковки.</summary>
    [MemberNotNull(nameof(TimeZoneId))]
    public void ChangeTimeZone(string timeZoneId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(timeZoneId);
        TimeZoneId = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId).Id;
    }

    /// <summary>Задаёт новый непустой альтернативный адрес.</summary>
    [MemberNotNull(nameof(AlternativeAddress))]
    public void ChangeAlternativeAddress(string address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        AlternativeAddress = address;
    }
}
