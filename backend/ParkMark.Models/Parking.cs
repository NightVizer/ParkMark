using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace ParkMark.Models;

public class Parking
{
    private Guid Id { get; }

    private string Name { get; set; }

    private string TimeZoneId { get; set; }

    private string AlternativeAddress { get; set; }

    private HashSet<Floor> Floors { get; }

    /// <summary>Создаёт парковку, проверяет её данные и принадлежность переданных этажей.</summary>
    public Parking(
        string name,
        string timeZoneId,
        string alternativeAddress,
        HashSet<Floor>? floors = null,
        Guid? id = null)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(id));

        Rename(name);
        ChangeTimeZone(timeZoneId);
        ChangeAlternativeAddress(alternativeAddress);
        Id = id ?? Guid.NewGuid();
        Floors = floors is null ? [] : new HashSet<Floor>(floors);
        if (Floors.Any(floor => floor is null || !floor.BelongsToParking(Id)))
            throw new ArgumentException("Все этажи должны принадлежать этой парковке.", nameof(floors));
    }

    /// <summary>Возвращает идентификатор парковки.</summary>
    public Guid GetId() => Id;

    /// <summary>Возвращает снимок набора этажей парковки.</summary>
    public IReadOnlyCollection<Floor> GetFloors() => Floors.ToImmutableHashSet();

    /// <summary>Добавляет в набор этаж, принадлежащий этой парковке.</summary>
    public void AddFloor(Floor floor)
    {
        ArgumentNullException.ThrowIfNull(floor);
        if (!floor.BelongsToParking(Id))
            throw new ArgumentException("Этаж принадлежит другой парковке.", nameof(floor));

        Floors.Add(floor);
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
