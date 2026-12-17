using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;
using static ParkMark.BusinessLogic.Tests.Bookings.TestBookings;

namespace ParkMark.BusinessLogic.Tests.Bookings;

/// <summary>Проверяет входные данные правил брони: снимок парковки и ожидающую бронь.</summary>
public sealed class BookingSnapshotTests
{
    /// <summary>Проверяет, что снимок сохраняет парковку, день, полночь, места и ожидающие брони.</summary>
    [Fact]
    public void SnapshotKeepsItsFacts()
    {
        var spot = TestSpots.Free();
        var owner = Employee();
        var waiting = new WaitingBooking(Waiting(owner), owner);

        var snapshot = new BookingSnapshot(TestSpots.ParkingId, Day, Midnight, [spot], [waiting]);

        Assert.Equal(TestSpots.ParkingId, snapshot.ParkingId);
        Assert.Equal(Day, snapshot.Day);
        Assert.Equal(Midnight, snapshot.MidnightUtc);
        Assert.Same(spot, Assert.Single(snapshot.Spots));
        Assert.Same(waiting, Assert.Single(snapshot.Waiting));
    }

    /// <summary>Проверяет, что снимок не создаётся без парковки.</summary>
    [Fact]
    public void SnapshotRequiresParking()
    {
        Assert.Throws<ArgumentException>(() => new BookingSnapshot(Guid.Empty, Day, Midnight, [], []));
    }

    /// <summary>Проверяет, что место другой парковки в снимок не попадает.</summary>
    [Fact]
    public void SnapshotRejectsSpotOfAnotherParking()
    {
        var foreign = new SpotFacts(Guid.NewGuid(), new ParkingSpot("A1"), heldBookingId: null);

        Assert.Throws<ArgumentException>(() => new BookingSnapshot(TestSpots.ParkingId, Day, Midnight, [foreign], []));
    }

    /// <summary>Проверяет, что бронь другой парковки в снимок не попадает.</summary>
    [Fact]
    public void SnapshotRejectsWaitingBookingOfAnotherParking()
    {
        var owner = Employee();
        var foreign = new WaitingBooking(new Booking(owner.Id, Guid.NewGuid(), TestBookings.CreatedAt), owner);

        Assert.Throws<ArgumentException>(() => new BookingSnapshot(TestSpots.ParkingId, Day, Midnight, [], [foreign]));
    }

    /// <summary>Проверяет, что ожидающая бронь сохраняет бронь и владельца.</summary>
    [Fact]
    public void WaitingBookingKeepsBookingAndOwner()
    {
        var owner = Employee();
        var booking = Offered(owner);

        var waiting = new WaitingBooking(booking, owner);

        Assert.Same(booking, waiting.Booking);
        Assert.Same(owner, waiting.Owner);
    }

    /// <summary>Проверяет, что владелец ожидающей брони должен совпадать с пользователем брони.</summary>
    [Fact]
    public void WaitingBookingRequiresOwnerOfBooking()
    {
        Assert.Throws<ArgumentException>(() => new WaitingBooking(Waiting(Employee()), Employee()));
    }

    /// <summary>Проверяет, что ожидающей может быть только бронь до прибытия.</summary>
    [Theory]
    [InlineData(BookingStatus.Completed)]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Expired)]
    public void WaitingBookingRejectsEndedBooking(BookingStatus status)
    {
        var owner = Employee();

        Assert.Throws<ArgumentException>(() => new WaitingBooking(Ended(owner, status), owner));
    }

    /// <summary>Проверяет, что назначенная бронь не считается ожидающей.</summary>
    [Fact]
    public void WaitingBookingRejectsAssignedBooking()
    {
        var owner = Employee();

        Assert.Throws<ArgumentException>(() => new WaitingBooking(Assigned(owner, Guid.NewGuid()), owner));
    }
}
