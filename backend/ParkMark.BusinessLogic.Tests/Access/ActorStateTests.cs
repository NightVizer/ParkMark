using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Access;

/// <summary>Проверяет единое определение активного состояния пользователя.</summary>
public sealed class ActorStateTests
{
    /// <summary>Проверяет, что без действующей брони и занятого места активного состояния нет.</summary>
    [Fact]
    public void UserWithoutBookingAndSpotHasNoActiveState()
    {
        var actor = new ActorState(TestUsers.Create(), activeBookingId: null, occupiedSpotId: null);

        Assert.False(actor.HasActiveState);
    }

    /// <summary>Проверяет, что действующая бронь даёт активное состояние.</summary>
    [Fact]
    public void ActiveBookingMakesStateActive()
    {
        var actor = new ActorState(TestUsers.Create(), activeBookingId: Guid.NewGuid(), occupiedSpotId: null);

        Assert.True(actor.HasActiveState);
    }

    /// <summary>Проверяет, что занятое место даёт активное состояние.</summary>
    [Fact]
    public void OccupiedSpotMakesStateActive()
    {
        var actor = new ActorState(TestUsers.Create(), activeBookingId: null, occupiedSpotId: Guid.NewGuid());

        Assert.True(actor.HasActiveState);
    }

    /// <summary>Проверяет, что входные данные сохраняют переданные факты без изменений.</summary>
    [Fact]
    public void ActorStateKeepsPassedFacts()
    {
        var user = TestUsers.Create(UserRole.Admin);
        var bookingId = Guid.NewGuid();
        var spotId = Guid.NewGuid();

        var actor = new ActorState(user, bookingId, spotId);

        Assert.Same(user, actor.User);
        Assert.Equal(bookingId, actor.ActiveBookingId);
        Assert.Equal(spotId, actor.OccupiedSpotId);
    }

    /// <summary>Проверяет, что факты без пользователя не создаются.</summary>
    [Fact]
    public void ActorStateRequiresUser()
    {
        Assert.Throws<ArgumentNullException>(() => new ActorState(null!, null, null));
    }
}
