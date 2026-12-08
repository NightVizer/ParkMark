using ParkMark.BusinessLogic.Analytics;
using ParkMark.Models;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Analytics;

/// <summary>Проверяет входные данные аналитики, которые координация передаёт правилам.</summary>
public sealed class AnalyticsInputsTests
{
    private static readonly DateTimeOffset BucketStart = new(2026, 12, 7, 8, 0, 0, TimeSpan.Zero);

    /// <summary>Проверяет, что окно сохраняет границы, в том числе неверные: их отклоняет правило исходом, а не исключением.</summary>
    [Fact]
    public void WindowKeepsBoundsEvenIfReversed()
    {
        var window = new AnalyticsWindow(BucketStart, BucketStart.AddHours(-1));

        Assert.Equal(BucketStart, window.From);
        Assert.Equal(BucketStart.AddHours(-1), window.To);
    }

    /// <summary>Проверяет, что факты о месте сохраняют место, статус и активность.</summary>
    [Fact]
    public void SpotLoadFactsKeepValues()
    {
        var spotId = Guid.NewGuid();

        var facts = new SpotLoadFacts(spotId, SpotStatus.Questioned, isActive: false);

        Assert.Equal(spotId, facts.SpotId);
        Assert.Equal(SpotStatus.Questioned, facts.Status);
        Assert.False(facts.IsActive);
    }

    /// <summary>Проверяет, что факты о месте требуют идентификатор места.</summary>
    [Fact]
    public void SpotLoadFactsRequireSpotId()
    {
        Assert.Throws<ArgumentException>(() => new SpotLoadFacts(Guid.Empty, SpotStatus.Free, isActive: true));
    }

    /// <summary>Проверяет, что факты о месте не принимают неизвестный статус.</summary>
    [Fact]
    public void SpotLoadFactsRejectUnknownStatus()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpotLoadFacts(Guid.NewGuid(), (SpotStatus)42, isActive: true));
    }

    /// <summary>Проверяет, что срез этажа сохраняет этаж, начало интервала и места; у пустого этажа список пуст.</summary>
    [Fact]
    public void SnapshotKeepsValuesAndAllowsEmptyFloor()
    {
        var floorId = Guid.NewGuid();

        var snapshot = new FloorOccupancySnapshot(floorId, BucketStart, []);

        Assert.Equal(floorId, snapshot.FloorId);
        Assert.Equal(BucketStart, snapshot.BucketStart);
        Assert.Empty(snapshot.Spots);
    }

    /// <summary>Проверяет, что срез требует идентификатор этажа.</summary>
    [Fact]
    public void SnapshotRequiresFloorId()
    {
        Assert.Throws<ArgumentException>(() => new FloorOccupancySnapshot(Guid.Empty, BucketStart, []));
    }

    /// <summary>Проверяет, что срез требует список мест.</summary>
    [Fact]
    public void SnapshotRequiresSpots()
    {
        Assert.Throws<ArgumentNullException>(() => new FloorOccupancySnapshot(Guid.NewGuid(), BucketStart, null!));
    }

    /// <summary>Проверяет, что в срезе каждое место встречается один раз.</summary>
    [Fact]
    public void SnapshotRejectsDuplicateSpot()
    {
        var spotId = Guid.NewGuid();
        var spots = new[]
        {
            new SpotLoadFacts(spotId, SpotStatus.Free, isActive: true),
            new SpotLoadFacts(spotId, SpotStatus.Occupied, isActive: true)
        };

        Assert.Throws<ArgumentException>(() => new FloorOccupancySnapshot(Guid.NewGuid(), BucketStart, spots));
    }

    /// <summary>Проверяет, что срез не принимает пустой элемент в списке мест.</summary>
    [Fact]
    public void SnapshotRejectsNullSpot()
    {
        Assert.Throws<ArgumentException>(() => new FloorOccupancySnapshot(Guid.NewGuid(), BucketStart, [null!]));
    }
}
