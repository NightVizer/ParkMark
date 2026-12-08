namespace ParkMark.BusinessLogic.Analytics;

/// <summary>
/// Срез этажа на начало интервала: по одному <see cref="SpotLoadFacts"/> на каждое место этажа. У пустого этажа список
/// пуст. Пропуск среза означает отсутствие данных, а не нулевую загрузку.
/// </summary>
public sealed class FloorOccupancySnapshot
{
    /// <summary>Создаёт срез этажа на начало интервала.</summary>
    /// <param name="floorId">Этаж.</param>
    /// <param name="bucketStart">Начало интервала.</param>
    /// <param name="spots">Состояние каждого места этажа; место встречается один раз.</param>
    public FloorOccupancySnapshot(Guid floorId, DateTimeOffset bucketStart, IReadOnlyList<SpotLoadFacts> spots)
    {
        if (floorId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор этажа.", nameof(floorId));
        ArgumentNullException.ThrowIfNull(spots);
        if (spots.Any(spot => spot is null))
            throw new ArgumentException("Список мест содержит пустой элемент.", nameof(spots));
        if (spots.Select(spot => spot.SpotId).Distinct().Count() != spots.Count)
            throw new ArgumentException("Каждое место этажа должно встречаться в срезе один раз.", nameof(spots));

        FloorId = floorId;
        BucketStart = bucketStart;
        Spots = spots;
    }

    /// <summary>Этаж.</summary>
    public Guid FloorId { get; }

    /// <summary>Начало интервала.</summary>
    public DateTimeOffset BucketStart { get; }

    /// <summary>Состояние каждого места этажа на начало интервала.</summary>
    public IReadOnlyList<SpotLoadFacts> Spots { get; }
}
