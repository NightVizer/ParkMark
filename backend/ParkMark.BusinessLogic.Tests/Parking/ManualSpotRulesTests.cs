using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Access;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Parking;

/// <summary>Проверяет ручные действия «Занял» и «Освободить» через контракт <see cref="IManualSpotRules"/>.</summary>
public sealed class ManualSpotRulesTests
{
    private readonly IManualSpotRules _rules = BusinessLogicServices.Get<IManualSpotRules>();

    /// <summary>Сотрудник без действующей брони и занятого места.</summary>
    private static ActorState Idle(params UserTag[] tags) => new(TestUsers.Create(UserRole.Employee, tags), null, null);

    /// <summary>Проверяет, что сотрудник без активного состояния занимает свободное подходящее место и вместимость уменьшается.</summary>
    [Fact]
    public void FreeSpotIsOccupiedWithoutActiveState()
    {
        var spot = TestSpots.Free();

        var decision = _rules.EvaluateOccupy(Idle(), spot);

        Assert.Equal(SpotRuleOutcome.Occupy, decision.Outcome);
        Assert.Equal(spot.Spot.Id, decision.SpotId);
        Assert.Null(decision.DisplacedBookingId);
        Assert.Null(decision.CancelledBookingId);
        Assert.Null(decision.Denial);
        Assert.True(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что общее место занять через «Занял» нельзя.</summary>
    [Fact]
    public void SharedSpotCannotBeOccupied()
    {
        var spot = TestSpots.Shared();

        var decision = _rules.EvaluateOccupy(Idle(), spot);

        Assert.Equal(SpotRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.Unavailable, decision.Denial);
        Assert.Equal(spot.Spot.Id, decision.SpotId);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что занятое другим сотрудником место занять нельзя.</summary>
    [Fact]
    public void OccupiedSpotCannotBeOccupied()
    {
        var decision = _rules.EvaluateOccupy(Idle(), TestSpots.Occupied());

        Assert.Equal(SpotRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.Unavailable, decision.Denial);
    }

    /// <summary>Проверяет, что место «под вопросом» занять нельзя.</summary>
    [Fact]
    public void QuestionedSpotCannotBeOccupied()
    {
        var decision = _rules.EvaluateOccupy(Idle(), TestSpots.Questioned());

        Assert.Equal(SpotRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.Unavailable, decision.Denial);
    }

    /// <summary>Проверяет, что закрытое место занять нельзя, как бы его ни закрыли.</summary>
    [Fact]
    public void ClosedSpotCannotBeOccupied()
    {
        Assert.Equal(SpotRuleDenial.Unavailable, _rules.EvaluateOccupy(Idle(), TestSpots.Closed()).Denial);
        Assert.Equal(SpotRuleDenial.Unavailable, _rules.EvaluateOccupy(Idle(), TestSpots.ClosedLater()).Denial);
    }

    /// <summary>Проверяет, что место для людей с инвалидностью без метки инвалидности занять нельзя: отказ «нет метки».</summary>
    [Fact]
    public void DisabilitySpotWithoutDisabilityTagIsDenied()
    {
        var decision = _rules.EvaluateOccupy(Idle(UserTag.ElectricVehicle), TestSpots.Free("A1", SpotTag.Invalid));

        Assert.Equal(SpotRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.MissingTag, decision.Denial);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что место для людей с инвалидностью занимает пользователь с меткой инвалидности.</summary>
    [Fact]
    public void DisabilitySpotIsOccupiedWithDisabilityTag()
    {
        var decision = _rules.EvaluateOccupy(Idle(UserTag.Disability), TestSpots.Free("A1", SpotTag.Invalid));

        Assert.Equal(SpotRuleOutcome.Occupy, decision.Outcome);
    }

    /// <summary>Проверяет, что зарядное место может занять и пользователь без метки электромобиля.</summary>
    [Fact]
    public void ChargingSpotIsOccupiedWithoutElectricVehicleTag()
    {
        var decision = _rules.EvaluateOccupy(Idle(), TestSpots.Free("A1", SpotTag.ElectricVehicleCharging));

        Assert.Equal(SpotRuleOutcome.Occupy, decision.Outcome);
    }

    /// <summary>Проверяет, что сотрудник, уже занявший другое место, не может занять ещё одно: отказ «уже занимает место».</summary>
    [Fact]
    public void OccupiedOtherSpotDeniesOccupy()
    {
        var actor = new ActorState(TestUsers.Create(), activeBookingId: null, occupiedSpotId: Guid.NewGuid());

        var decision = _rules.EvaluateOccupy(actor, TestSpots.Free());

        Assert.Equal(SpotRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.AlreadyOccupying, decision.Denial);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>
    /// Проверяет, что бронь не мешает занять любое место: ручное занятие отменяет собственную бронь сотрудника,
    /// а закрепление чужой брони на этом месте вытесняется (решение пользователя 2026-12-07).
    /// </summary>
    [Fact]
    public void OccupyCancelsOwnBookingHeldOnOtherSpot()
    {
        var ownBookingId = Guid.NewGuid();
        var otherBookingId = Guid.NewGuid();
        var actor = new ActorState(TestUsers.Create(), activeBookingId: ownBookingId, occupiedSpotId: null);

        var decision = _rules.EvaluateOccupy(actor, TestSpots.HeldBy(otherBookingId));

        Assert.Equal(SpotRuleOutcome.Occupy, decision.Outcome);
        Assert.Equal(ownBookingId, decision.CancelledBookingId);
        Assert.Equal(otherBookingId, decision.DisplacedBookingId);
        Assert.True(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что бронь без закрепления (в виртуальной очереди) отменяется ручным занятием свободного места.</summary>
    [Fact]
    public void OccupyCancelsVirtualBooking()
    {
        var bookingId = Guid.NewGuid();
        var actor = new ActorState(TestUsers.Create(), activeBookingId: bookingId, occupiedSpotId: null);

        var decision = _rules.EvaluateOccupy(actor, TestSpots.Free());

        Assert.Equal(SpotRuleOutcome.Occupy, decision.Outcome);
        Assert.Equal(bookingId, decision.CancelledBookingId);
        Assert.Null(decision.DisplacedBookingId);
    }

    /// <summary>
    /// Проверяет, что место, скрыто закреплённое за собственной бронью, занимается как любое другое: бронь отменяется,
    /// а своё закрепление вытесненным не считается.
    /// </summary>
    [Fact]
    public void OccupyOfOwnHeldSpotCancelsOwnBooking()
    {
        var bookingId = Guid.NewGuid();
        var actor = new ActorState(TestUsers.Create(), activeBookingId: bookingId, occupiedSpotId: null);
        var spot = TestSpots.HeldBy(bookingId);

        var decision = _rules.EvaluateOccupy(actor, spot);

        Assert.Equal(SpotRuleOutcome.Occupy, decision.Outcome);
        Assert.Equal(spot.Spot.Id, decision.SpotId);
        Assert.Equal(bookingId, decision.CancelledBookingId);
        Assert.Null(decision.DisplacedBookingId);
        Assert.True(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что бронь не позволяет занять второе место сотруднику, который уже занял другое, и не отменяется.</summary>
    [Fact]
    public void OwnHeldSpotIsDeniedWhenOtherSpotIsOccupied()
    {
        var bookingId = Guid.NewGuid();
        var actor = new ActorState(TestUsers.Create(), activeBookingId: bookingId, occupiedSpotId: Guid.NewGuid());

        var decision = _rules.EvaluateOccupy(actor, TestSpots.HeldBy(bookingId));

        Assert.Equal(SpotRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.AlreadyOccupying, decision.Denial);
        Assert.Null(decision.CancelledBookingId);
    }

    /// <summary>Проверяет, что место, закреплённое за чужой бронью, можно занять, и решение называет вытесненную бронь.</summary>
    [Fact]
    public void SpotHeldByOtherBookingIsOccupiedAndDisplacesHold()
    {
        var otherBookingId = Guid.NewGuid();

        var decision = _rules.EvaluateOccupy(Idle(), TestSpots.HeldBy(otherBookingId));

        Assert.Equal(SpotRuleOutcome.Occupy, decision.Outcome);
        Assert.Equal(otherBookingId, decision.DisplacedBookingId);
        Assert.True(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что своё закрепление не позволяет занять место, которое уже занял другой сотрудник, и бронь при отказе не отменяется.</summary>
    [Fact]
    public void OwnHoldOnOccupiedSpotIsUnavailable()
    {
        var bookingId = Guid.NewGuid();
        var actor = new ActorState(TestUsers.Create(), activeBookingId: bookingId, occupiedSpotId: null);

        var decision = _rules.EvaluateOccupy(actor, TestSpots.Occupied(heldBookingId: bookingId));

        Assert.Equal(SpotRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.Unavailable, decision.Denial);
        Assert.Null(decision.CancelledBookingId);
    }

    /// <summary>Проверяет порядок причин: занятое сотрудником место сообщается раньше недоступности места.</summary>
    [Fact]
    public void AlreadyOccupyingIsReportedBeforeUnavailable()
    {
        var actor = new ActorState(TestUsers.Create(), activeBookingId: null, occupiedSpotId: Guid.NewGuid());

        var decision = _rules.EvaluateOccupy(actor, TestSpots.Occupied());

        Assert.Equal(SpotRuleDenial.AlreadyOccupying, decision.Denial);
    }

    /// <summary>Проверяет порядок причин: недоступность места сообщается раньше отсутствия метки.</summary>
    [Fact]
    public void UnavailableIsReportedBeforeMissingTag()
    {
        var spot = new SpotFacts(
            TestSpots.ParkingId,
            new ParkingSpot("A1", [SpotTag.Invalid], SpotStatus.Unavailable),
            heldBookingId: null);

        var decision = _rules.EvaluateOccupy(Idle(), spot);

        Assert.Equal(SpotRuleDenial.Unavailable, decision.Denial);
    }

    /// <summary>Проверяет, что сотрудник освобождает своё занятое место, а вместимость при этом не уменьшается.</summary>
    [Fact]
    public void OwnOccupiedSpotIsReleased()
    {
        var user = TestUsers.Create();
        var spot = TestSpots.OccupiedBy(user.Id);

        var decision = _rules.EvaluateRelease(user, spot);

        Assert.Equal(SpotRuleOutcome.Release, decision.Outcome);
        Assert.Equal(spot.Spot.Id, decision.SpotId);
        Assert.Null(decision.Denial);
        Assert.Null(decision.DisplacedBookingId);
        Assert.Null(decision.CancelledBookingId);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что своё место «под вопросом» тоже можно освободить.</summary>
    [Fact]
    public void OwnQuestionedSpotIsReleased()
    {
        var user = TestUsers.Create();

        var decision = _rules.EvaluateRelease(user, TestSpots.QuestionedFor(user.Id));

        Assert.Equal(SpotRuleOutcome.Release, decision.Outcome);
    }

    /// <summary>Проверяет, что своё занятое место, закрытое администратором без освобождения, можно освободить.</summary>
    [Fact]
    public void OwnSpotClosedWhileOccupiedIsReleased()
    {
        var user = TestUsers.Create();

        var decision = _rules.EvaluateRelease(user, TestSpots.ClosedWhileOccupiedBy(user.Id));

        Assert.Equal(SpotRuleOutcome.Release, decision.Outcome);
    }

    /// <summary>Проверяет, что чужое занятое место освободить нельзя: отказ «не тот владелец».</summary>
    [Fact]
    public void SpotOccupiedByOtherIsNotReleased()
    {
        var spot = TestSpots.OccupiedBy(Guid.NewGuid());

        var decision = _rules.EvaluateRelease(TestUsers.Create(), spot);

        Assert.Equal(SpotRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.NotOwner, decision.Denial);
        Assert.Equal(spot.Spot.Id, decision.SpotId);
    }

    /// <summary>Проверяет, что чужое место «под вопросом» освободить нельзя.</summary>
    [Fact]
    public void QuestionedSpotOfOtherIsNotReleased()
    {
        var decision = _rules.EvaluateRelease(TestUsers.Create(), TestSpots.QuestionedFor(Guid.NewGuid()));

        Assert.Equal(SpotRuleDenial.NotOwner, decision.Denial);
    }

    /// <summary>Проверяет, что незанятое место освободить нельзя: у него нет занявшего, значит, и владельца.</summary>
    [Fact]
    public void FreeSpotIsNotReleased()
    {
        var decision = _rules.EvaluateRelease(TestUsers.Create(), TestSpots.Free());

        Assert.Equal(SpotRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.NotOwner, decision.Denial);
    }

    /// <summary>Проверяет, что правила требуют входные данные.</summary>
    [Fact]
    public void NullArgumentsAreRejected()
    {
        var user = TestUsers.Create();

        Assert.Throws<ArgumentNullException>(() => _rules.EvaluateOccupy(null!, TestSpots.Free()));
        Assert.Throws<ArgumentNullException>(() => _rules.EvaluateOccupy(Idle(), null!));
        Assert.Throws<ArgumentNullException>(() => _rules.EvaluateRelease(null!, TestSpots.Free()));
        Assert.Throws<ArgumentNullException>(() => _rules.EvaluateRelease(user, null!));
    }
}
