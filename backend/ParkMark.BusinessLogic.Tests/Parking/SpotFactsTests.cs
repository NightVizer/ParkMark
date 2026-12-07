using ParkMark.BusinessLogic.Parking;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Parking;

/// <summary>Проверяет общие факты о месте, которые координация передаёт правилам.</summary>
public sealed class SpotFactsTests
{
    /// <summary>Проверяет, что факты сохраняют парковку, место и закрепление брони.</summary>
    [Fact]
    public void FactsKeepParkingSpotAndHold()
    {
        var parkingId = Guid.NewGuid();
        var spot = new ParkingSpot("A1");
        var bookingId = Guid.NewGuid();

        var facts = new SpotFacts(parkingId, spot, bookingId);

        Assert.Equal(parkingId, facts.ParkingId);
        Assert.Same(spot, facts.Spot);
        Assert.Equal(bookingId, facts.HeldBookingId);
    }

    /// <summary>Проверяет, что место может быть без закрепления.</summary>
    [Fact]
    public void FactsAllowSpotWithoutHold()
    {
        var facts = new SpotFacts(Guid.NewGuid(), new ParkingSpot("A1"), heldBookingId: null);

        Assert.Null(facts.HeldBookingId);
    }

    /// <summary>Проверяет, что факты не создаются без места.</summary>
    [Fact]
    public void FactsRequireSpot()
    {
        Assert.Throws<ArgumentNullException>(() => new SpotFacts(Guid.NewGuid(), null!, heldBookingId: null));
    }

    /// <summary>Проверяет, что факты не создаются без парковки.</summary>
    [Fact]
    public void FactsRequireParking()
    {
        Assert.Throws<ArgumentException>(() => new SpotFacts(Guid.Empty, new ParkingSpot("A1"), heldBookingId: null));
    }

    /// <summary>Проверяет, что закрепление не может ссылаться на пустой идентификатор брони.</summary>
    [Fact]
    public void FactsRejectEmptyHeldBookingId()
    {
        Assert.Throws<ArgumentException>(() => new SpotFacts(Guid.NewGuid(), new ParkingSpot("A1"), Guid.Empty));
    }

    /// <summary>Проверяет, что факты сохраняют назначенную бронь занятого места, а без неё она не задана.</summary>
    [Fact]
    public void FactsKeepAssignedBooking()
    {
        var bookingId = Guid.NewGuid();

        var assigned = new SpotFacts(Guid.NewGuid(), new ParkingSpot("A1"), heldBookingId: null, assignedBookingId: bookingId);
        var plain = new SpotFacts(Guid.NewGuid(), new ParkingSpot("A1"), heldBookingId: null);

        Assert.Equal(bookingId, assigned.AssignedBookingId);
        Assert.Null(plain.AssignedBookingId);
    }

    /// <summary>Проверяет, что назначение не может ссылаться на пустой идентификатор брони.</summary>
    [Fact]
    public void FactsRejectEmptyAssignedBookingId()
    {
        Assert.Throws<ArgumentException>(
            () => new SpotFacts(Guid.NewGuid(), new ParkingSpot("A1"), heldBookingId: null, assignedBookingId: Guid.Empty));
    }
}
