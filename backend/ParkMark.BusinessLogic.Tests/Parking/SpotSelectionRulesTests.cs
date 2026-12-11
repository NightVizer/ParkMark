using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Access;
using ParkMark.Models;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Parking;

/// <summary>Проверяет выбор места для брони через контракт <see cref="ISpotSelectionRules"/>.</summary>
public sealed class SpotSelectionRulesTests
{
    private readonly ISpotSelectionRules _rules = BusinessLogicServices.Get<ISpotSelectionRules>();

    /// <summary>Проверяет, что без мест выбор даёт «кандидата нет» без места.</summary>
    [Fact]
    public void NoSpotsGiveNoCandidate()
    {
        var selection = _rules.PickSpot(TestUsers.Create(), [], ownBookingId: null);

        AssertNoCandidate(selection);
    }

    /// <summary>Проверяет, что единственное свободное подходящее место выбирается.</summary>
    [Fact]
    public void SingleFreeSpotIsSelected()
    {
        var free = TestSpots.Free();

        var selection = _rules.PickSpot(TestUsers.Create(), [free], ownBookingId: null);

        AssertSelected(free, selection);
    }

    /// <summary>Проверяет, что общие, закрытые, занятые места и места «под вопросом» не выбираются.</summary>
    [Fact]
    public void SpotsOutsideCapacityAreNeverSelected()
    {
        var spots = new[]
        {
            TestSpots.Shared("A1"),
            TestSpots.Closed("A2"),
            TestSpots.ClosedLater("A3"),
            TestSpots.Occupied("A4"),
            TestSpots.Questioned("A5")
        };

        var selection = _rules.PickSpot(TestUsers.Create(), spots, ownBookingId: null);

        AssertNoCandidate(selection);
    }

    /// <summary>Проверяет, что место для людей с инвалидностью не выбирается пользователю без метки инвалидности.</summary>
    [Fact]
    public void DisabilitySpotIsNotSelectedForUserWithoutDisabilityTag()
    {
        var spots = new[] { TestSpots.Free("A1", SpotTag.Invalid) };

        var selection = _rules.PickSpot(TestUsers.Create(), spots, ownBookingId: null);

        AssertNoCandidate(selection);
    }

    /// <summary>Проверяет, что место для людей с инвалидностью выбирается пользователю с меткой инвалидности.</summary>
    [Fact]
    public void DisabilitySpotIsSelectedForUserWithDisabilityTag()
    {
        var disabilitySpot = TestSpots.Free("A1", SpotTag.Invalid);

        var selection = _rules.PickSpot(TestUsers.Create(UserRole.Employee, UserTag.Disability),
            [disabilitySpot], ownBookingId: null);

        AssertSelected(disabilitySpot, selection);
    }

    /// <summary>Проверяет, что пользователю с меткой инвалидности место для людей с инвалидностью выбирается раньше обычного.</summary>
    [Fact]
    public void DisabilitySpotIsPreferredForUserWithDisabilityTag()
    {
        var disabilitySpot = TestSpots.Free("A2", SpotTag.Invalid);
        var regular = TestSpots.WithLowerIdThan(disabilitySpot, () => TestSpots.Free("A1"));

        var selection = _rules.PickSpot(TestUsers.Create(UserRole.Employee, UserTag.Disability),
            [regular, disabilitySpot], ownBookingId: null);

        AssertSelected(disabilitySpot, selection);
    }

    /// <summary>Проверяет, что пользователю с метками инвалидности и электромобиля место для людей с инвалидностью выбирается раньше зарядного.</summary>
    [Fact]
    public void DisabilitySpotIsPreferredOverChargingSpotForUserWithBothTags()
    {
        var disabilitySpot = TestSpots.Free("A2", SpotTag.Invalid);
        var charging = TestSpots.WithLowerIdThan(disabilitySpot,
            () => TestSpots.Free("A1", SpotTag.ElectricVehicleCharging));
        var user = TestUsers.Create(UserRole.Employee, UserTag.Disability, UserTag.ElectricVehicle);

        var selection = _rules.PickSpot(user, [charging, disabilitySpot], ownBookingId: null);

        AssertSelected(disabilitySpot, selection);
    }

    /// <summary>Проверяет, что среди мест для людей с инвалидностью пользователю с меткой электромобиля зарядное выбирается раньше.</summary>
    [Fact]
    public void ChargingDisabilitySpotIsPreferredAmongDisabilitySpotsForUserWithBothTags()
    {
        var chargingDisabilitySpot = TestSpots.Free("A2", SpotTag.Invalid, SpotTag.ElectricVehicleCharging);
        var disabilitySpot = TestSpots.WithLowerIdThan(chargingDisabilitySpot,
            () => TestSpots.Free("A1", SpotTag.Invalid));
        var user = TestUsers.Create(UserRole.Employee, UserTag.Disability, UserTag.ElectricVehicle);

        var selection = _rules.PickSpot(user, [disabilitySpot, chargingDisabilitySpot], ownBookingId: null);

        AssertSelected(chargingDisabilitySpot, selection);
    }

    /// <summary>Проверяет, что собственное закрепление брони выбирается раньше места для людей с инвалидностью.</summary>
    [Fact]
    public void OwnHeldSpotIsSelectedBeforeDisabilitySpot()
    {
        var bookingId = Guid.NewGuid();
        var ownHeld = TestSpots.HeldBy(bookingId, "A2");
        var disabilitySpot = TestSpots.WithLowerIdThan(ownHeld, () => TestSpots.Free("A1", SpotTag.Invalid));

        var selection = _rules.PickSpot(TestUsers.Create(UserRole.Employee, UserTag.Disability),
            [disabilitySpot, ownHeld], bookingId);

        AssertSelected(ownHeld, selection);
    }

    /// <summary>Проверяет, что место, закреплённое за чужой бронью, не выдаётся новой брони.</summary>
    [Fact]
    public void SpotHeldByAnotherBookingIsNotSelectedForNewBooking()
    {
        var spots = new[] { TestSpots.HeldBy(Guid.NewGuid()) };

        var selection = _rules.PickSpot(TestUsers.Create(), spots, ownBookingId: null);

        AssertNoCandidate(selection);
    }

    /// <summary>Проверяет, что бронь при прибытии не может забрать место, закреплённое за другой бронью.</summary>
    [Fact]
    public void SpotHeldByAnotherBookingIsNotSelectedForOwnBooking()
    {
        var spots = new[] { TestSpots.HeldBy(Guid.NewGuid()) };

        var selection = _rules.PickSpot(TestUsers.Create(), spots, ownBookingId: Guid.NewGuid());

        AssertNoCandidate(selection);
    }

    /// <summary>Проверяет, что вместо чужого закрепления выбирается подходящее незакреплённое место.</summary>
    [Fact]
    public void UnheldSpotIsSelectedInsteadOfSpotHeldByAnotherBooking()
    {
        var heldByOther = TestSpots.HeldBy(Guid.NewGuid(), "A1");
        var free = TestSpots.Free("A2");

        var selection = _rules.PickSpot(TestUsers.Create(), [heldByOther, free], ownBookingId: Guid.NewGuid());

        AssertSelected(free, selection);
    }

    /// <summary>Проверяет, что собственное закрепление брони выбирается раньше незакреплённых мест любого приоритета.</summary>
    [Fact]
    public void OwnHeldSpotIsSelectedFirst()
    {
        var bookingId = Guid.NewGuid();
        var ownHeld = TestSpots.HeldBy(bookingId, "A1");
        var charging = TestSpots.Free("A2", SpotTag.ElectricVehicleCharging);
        var regular = TestSpots.Free("A3");
        var user = TestUsers.Create(UserRole.Employee, UserTag.ElectricVehicle);

        var selection = _rules.PickSpot(user, [charging, regular, ownHeld], bookingId);

        AssertSelected(ownHeld, selection);
    }

    /// <summary>Проверяет, что собственное закрепление на месте, которое уже заняли, не выбирается, и выбирается незакреплённое.</summary>
    [Fact]
    public void OccupiedOwnHeldSpotFallsBackToUnheldSpot()
    {
        var bookingId = Guid.NewGuid();
        var ownHeldButOccupied = TestSpots.Occupied("A1", heldBookingId: bookingId);
        var free = TestSpots.Free("A2");

        var selection = _rules.PickSpot(TestUsers.Create(), [ownHeldButOccupied, free], bookingId);

        AssertSelected(free, selection);
    }

    /// <summary>Проверяет, что пользователю без метки электромобиля обычное место выбирается раньше зарядного.</summary>
    [Fact]
    public void RegularSpotIsPreferredForUserWithoutElectricVehicleTag()
    {
        var regular = TestSpots.Free("A2");
        var charging = TestSpots.WithLowerIdThan(regular, () => TestSpots.Free("A1", SpotTag.ElectricVehicleCharging));

        var selection = _rules.PickSpot(TestUsers.Create(), [charging, regular], ownBookingId: null);

        AssertSelected(regular, selection);
    }

    /// <summary>Проверяет, что пользователю без метки электромобиля зарядное место достаётся, если обычных нет.</summary>
    [Fact]
    public void ChargingSpotIsSelectedForUserWithoutElectricVehicleTagWhenNoRegularSpot()
    {
        var charging = TestSpots.Free("A1", SpotTag.ElectricVehicleCharging);
        var occupiedRegular = TestSpots.Occupied("A2");

        var selection = _rules.PickSpot(TestUsers.Create(), [occupiedRegular, charging], ownBookingId: null);

        AssertSelected(charging, selection);
    }

    /// <summary>Проверяет, что пользователю с меткой электромобиля зарядное место выбирается раньше обычного.</summary>
    [Fact]
    public void ChargingSpotIsPreferredForUserWithElectricVehicleTag()
    {
        var charging = TestSpots.Free("A2", SpotTag.ElectricVehicleCharging);
        var regular = TestSpots.WithLowerIdThan(charging, () => TestSpots.Free("A1"));

        var selection = _rules.PickSpot(TestUsers.Create(UserRole.Employee, UserTag.ElectricVehicle),
            [regular, charging], ownBookingId: null);

        AssertSelected(charging, selection);
    }

    /// <summary>Проверяет, что пользователю с меткой электромобиля достаётся обычное место, если зарядных нет.</summary>
    [Fact]
    public void RegularSpotIsSelectedForUserWithElectricVehicleTagWhenNoChargingSpot()
    {
        var regular = TestSpots.Free("A1");

        var selection = _rules.PickSpot(TestUsers.Create(UserRole.Employee, UserTag.ElectricVehicle),
            [regular], ownBookingId: null);

        AssertSelected(regular, selection);
    }

    /// <summary>Проверяет, что при равном приоритете выбирается место с наименьшим идентификатором независимо от порядка списка.</summary>
    [Fact]
    public void EqualPriorityIsResolvedByLowestSpotIdRegardlessOfInputOrder()
    {
        var spots = new[] { TestSpots.Free("A1"), TestSpots.Free("A2"), TestSpots.Free("A3"), TestSpots.Free("A4") };
        var lowestId = spots.Select(spot => spot.Spot.Id).Min();
        var user = TestUsers.Create();

        var forward = _rules.PickSpot(user, spots, ownBookingId: null);
        var backward = _rules.PickSpot(user, spots.Reverse().ToArray(), ownBookingId: null);

        Assert.Equal(lowestId, forward.SpotId);
        Assert.Equal(lowestId, backward.SpotId);
    }

    /// <summary>Проверяет, что выбор места не меняет переданные места и не снимает закрепления.</summary>
    [Fact]
    public void PickSpotDoesNotChangeSpots()
    {
        var bookingId = Guid.NewGuid();
        var ownHeld = TestSpots.HeldBy(bookingId, "A1");
        var free = TestSpots.Free("A2");

        _rules.PickSpot(TestUsers.Create(), [ownHeld, free], bookingId);

        Assert.Equal(SpotStatus.Free, ownHeld.Spot.Status);
        Assert.Null(ownHeld.Spot.OccupantUserId);
        Assert.Equal(bookingId, ownHeld.HeldBookingId);
        Assert.Equal(SpotStatus.Free, free.Spot.Status);
    }

    /// <summary>Проверяет, что без пользователя или списка мест выбор не выполняется.</summary>
    [Fact]
    public void PickSpotRequiresUserAndSpots()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.PickSpot(null!, [], ownBookingId: null));
        Assert.Throws<ArgumentNullException>(() => _rules.PickSpot(TestUsers.Create(), null!, ownBookingId: null));
    }

    /// <summary>Проверяет, что выбрано указанное место.</summary>
    private static void AssertSelected(SpotFacts expected, SpotSelection selection)
    {
        Assert.Equal(SpotSelectionOutcome.Selected, selection.Outcome);
        Assert.Equal(expected.Spot.Id, selection.SpotId);
    }

    /// <summary>Проверяет исход «кандидата нет» без места.</summary>
    private static void AssertNoCandidate(SpotSelection selection)
    {
        Assert.Equal(SpotSelectionOutcome.NoCandidate, selection.Outcome);
        Assert.Null(selection.SpotId);
    }
}
