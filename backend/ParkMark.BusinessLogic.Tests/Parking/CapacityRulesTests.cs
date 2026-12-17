using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Access;
using ParkMark.Models;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Parking;

/// <summary>Проверяет личную вместимость N и признак свободной вместимости через контракт <see cref="ICapacityRules"/>.</summary>
public sealed class CapacityRulesTests
{
    private readonly ICapacityRules _rules = BusinessLogicServices.Get<ICapacityRules>();

    /// <summary>Проверяет, что без мест вместимость равна нулю.</summary>
    [Fact]
    public void NoSpotsGiveZeroCapacity()
    {
        Assert.Equal(0, _rules.CountCapacity(TestUsers.Create(), []));
    }

    /// <summary>Проверяет, что каждое активное свободное обычное место входит во вместимость.</summary>
    [Fact]
    public void FreeActiveSpotsAreCounted()
    {
        var spots = new[] { TestSpots.Free("A1"), TestSpots.Free("A2"), TestSpots.Free("A3") };

        Assert.Equal(3, _rules.CountCapacity(TestUsers.Create(), spots));
    }

    /// <summary>Проверяет, что общее место во вместимость не входит.</summary>
    [Fact]
    public void SharedSpotIsNotCounted()
    {
        Assert.Equal(0, _rules.CountCapacity(TestUsers.Create(), [TestSpots.Shared()]));
    }

    /// <summary>Проверяет, что закрытое место во вместимость не входит, как бы его ни закрыли.</summary>
    [Fact]
    public void ClosedSpotIsNotCounted()
    {
        var spots = new[] { TestSpots.Closed("A1"), TestSpots.ClosedLater("A2") };

        Assert.Equal(0, _rules.CountCapacity(TestUsers.Create(), spots));
    }

    /// <summary>Проверяет, что занятое место во вместимость не входит.</summary>
    [Fact]
    public void OccupiedSpotIsNotCounted()
    {
        Assert.Equal(0, _rules.CountCapacity(TestUsers.Create(), [TestSpots.Occupied()]));
    }

    /// <summary>Проверяет, что место «под вопросом» во вместимость не входит.</summary>
    [Fact]
    public void QuestionedSpotIsNotCounted()
    {
        Assert.Equal(0, _rules.CountCapacity(TestUsers.Create(), [TestSpots.Questioned()]));
    }

    /// <summary>Проверяет, что место для людей с инвалидностью не входит в N пользователя без метки инвалидности.</summary>
    [Fact]
    public void DisabilitySpotIsNotCountedForUserWithoutDisabilityTag()
    {
        var spots = new[] { TestSpots.Free("A1", SpotTag.Invalid) };

        Assert.Equal(0, _rules.CountCapacity(TestUsers.Create(UserRole.Employee, UserTag.ElectricVehicle), spots));
    }

    /// <summary>Проверяет, что место для людей с инвалидностью входит в N пользователя с меткой инвалидности.</summary>
    [Fact]
    public void DisabilitySpotIsCountedForUserWithDisabilityTag()
    {
        var spots = new[] { TestSpots.Free("A1", SpotTag.Invalid), TestSpots.Free("A2") };

        Assert.Equal(2, _rules.CountCapacity(TestUsers.Create(UserRole.Employee, UserTag.Disability), spots));
    }

    /// <summary>Проверяет, что зарядное место входит в N и пользователя без метки электромобиля: метка влияет только на приоритет.</summary>
    [Fact]
    public void ChargingSpotIsCountedForUserWithoutElectricVehicleTag()
    {
        var spots = new[] { TestSpots.Free("A1", SpotTag.ElectricVehicleCharging) };

        Assert.Equal(1, _rules.CountCapacity(TestUsers.Create(), spots));
    }

    /// <summary>Проверяет, что свободное место, скрыто закреплённое за чужой бронью, всё равно входит в N.</summary>
    [Fact]
    public void SpotHeldByAnotherBookingIsCounted()
    {
        var spots = new[] { TestSpots.HeldBy(Guid.NewGuid(), "A1"), TestSpots.Free("A2") };

        Assert.Equal(2, _rules.CountCapacity(TestUsers.Create(), spots));
    }

    /// <summary>Проверяет, что закрепление не возвращает во вместимость занятое место.</summary>
    [Fact]
    public void OccupiedHeldSpotIsNotCounted()
    {
        Assert.Equal(0, _rules.CountCapacity(TestUsers.Create(), [TestSpots.Occupied(heldBookingId: Guid.NewGuid())]));
    }

    /// <summary>Проверяет подсчёт N на смешанной парковке: входят только свободные активные места, допустимые по меткам.</summary>
    [Fact]
    public void MixedParkingCountsOnlyUsableSpots()
    {
        var spots = new[]
        {
            TestSpots.Free("A1"),
            TestSpots.Free("A2", SpotTag.ElectricVehicleCharging),
            TestSpots.HeldBy(Guid.NewGuid(), "A3"),
            TestSpots.Free("A4", SpotTag.Invalid),
            TestSpots.Shared("A5"),
            TestSpots.Closed("A6"),
            TestSpots.Occupied("A7"),
            TestSpots.Questioned("A8")
        };

        Assert.Equal(3, _rules.CountCapacity(TestUsers.Create(), spots));
        Assert.Equal(4, _rules.CountCapacity(TestUsers.Create(UserRole.Employee, UserTag.Disability), spots));
    }

    /// <summary>Проверяет, что подсчёт вместимости не меняет переданные места и пользователя.</summary>
    [Fact]
    public void CountCapacityDoesNotChangeSpotsOrUser()
    {
        var user = TestUsers.Create(UserRole.Employee, UserTag.Disability);
        var free = TestSpots.Free("A1", SpotTag.Invalid);
        var occupied = TestSpots.Occupied("A2");

        _rules.CountCapacity(user, [free, occupied]);

        Assert.Equal(SpotStatus.Free, free.Spot.Status);
        Assert.Equal(SpotStatus.Occupied, occupied.Spot.Status);
        Assert.Equal([UserTag.Disability], user.Tags);
    }

    /// <summary>Проверяет, что без пользователя или списка мест N не считается.</summary>
    [Fact]
    public void CountCapacityRequiresUserAndSpots()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.CountCapacity(null!, []));
        Assert.Throws<ArgumentNullException>(() => _rules.CountCapacity(TestUsers.Create(), null!));
    }

    /// <summary>Проверяет, что свободное активное обычное место подходит пользователю.</summary>
    [Fact]
    public void FreeActiveSpotIsUsableByUser()
    {
        Assert.True(_rules.IsUsableBy(TestUsers.Create(), TestSpots.Free()));
    }

    /// <summary>Проверяет, что место вне вместимости — занятое, «под вопросом», закрытое или общее — не подходит никому.</summary>
    [Fact]
    public void SpotOutsideCapacityIsNotUsable()
    {
        var user = TestUsers.Create(UserRole.Employee, UserTag.Disability, UserTag.ElectricVehicle);

        Assert.False(_rules.IsUsableBy(user, TestSpots.Occupied()));
        Assert.False(_rules.IsUsableBy(user, TestSpots.Questioned()));
        Assert.False(_rules.IsUsableBy(user, TestSpots.Closed()));
        Assert.False(_rules.IsUsableBy(user, TestSpots.ClosedLater()));
        Assert.False(_rules.IsUsableBy(user, TestSpots.Shared()));
    }

    /// <summary>Проверяет, что место для людей с инвалидностью подходит только пользователю с меткой инвалидности.</summary>
    [Fact]
    public void DisabilitySpotIsUsableOnlyWithDisabilityTag()
    {
        var spot = TestSpots.Free("A1", SpotTag.Invalid);

        Assert.False(_rules.IsUsableBy(TestUsers.Create(UserRole.Employee, UserTag.ElectricVehicle), spot));
        Assert.True(_rules.IsUsableBy(TestUsers.Create(UserRole.Employee, UserTag.Disability), spot));
    }

    /// <summary>Проверяет, что зарядное место подходит и пользователю без метки электромобиля.</summary>
    [Fact]
    public void ChargingSpotIsUsableWithoutElectricVehicleTag()
    {
        Assert.True(_rules.IsUsableBy(TestUsers.Create(), TestSpots.Free("A1", SpotTag.ElectricVehicleCharging)));
    }

    /// <summary>Проверяет, что скрытое закрепление чужой брони не делает место неподходящим: закрепление не видно.</summary>
    [Fact]
    public void SpotHeldByAnotherBookingIsUsable()
    {
        Assert.True(_rules.IsUsableBy(TestUsers.Create(), TestSpots.HeldBy(Guid.NewGuid())));
    }

    /// <summary>Проверяет, что одно место подходит пользователю тогда и только тогда, когда оно входит в его N.</summary>
    [Fact]
    public void UsableSpotsAreExactlyThoseCountedInCapacity()
    {
        var user = TestUsers.Create(UserRole.Employee, UserTag.Disability);
        var spots = new[]
        {
            TestSpots.Free("A1"),
            TestSpots.Free("A2", SpotTag.Invalid),
            TestSpots.Occupied("A3"),
            TestSpots.Closed("A4")
        };

        Assert.Equal(_rules.CountCapacity(user, spots), spots.Count(spot => _rules.IsUsableBy(user, spot)));
        Assert.Equal(2, spots.Count(spot => _rules.IsUsableBy(user, spot)));
    }

    /// <summary>Проверяет, что без пользователя или места решение не принимается.</summary>
    [Fact]
    public void IsUsableByRequiresUserAndSpot()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.IsUsableBy(null!, TestSpots.Free()));
        Assert.Throws<ArgumentNullException>(() => _rules.IsUsableBy(TestUsers.Create(), null!));
    }

    /// <summary>Проверяет единое определение свободной вместимости без учёта меток: только активное свободное место.</summary>
    [Theory]
    [InlineData(SpotStatus.Free, true, true)]
    [InlineData(SpotStatus.Free, false, false)]
    [InlineData(SpotStatus.Occupied, true, false)]
    [InlineData(SpotStatus.Questioned, true, false)]
    [InlineData(SpotStatus.Unavailable, false, false)]
    [InlineData(SpotStatus.Mutual, true, false)]
    public void IsFreeCapacityAcceptsOnlyActiveFreeSpot(SpotStatus status, bool isActive, bool expected)
    {
        Assert.Equal(expected, _rules.IsFreeCapacity(status, isActive));
    }
}
