using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Access;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Parking;

/// <summary>
/// Проверяет действия администратора с местом через контракт <see cref="IAdminSpotRules"/>: закрытие и открытие,
/// освобождение с вопросом владельцу и без, назначение и «Освободить все».
/// </summary>
public sealed class AdminSpotRulesTests
{
    private const string Reason = "Ошибочная отметка";

    private static readonly Guid AdminId = Guid.NewGuid();

    private readonly IAdminSpotRules _rules = BusinessLogicServices.Get<IAdminSpotRules>();

    /// <summary>Действие администратора с причиной над указанным местом.</summary>
    private static AdminAction Act(AdminActionKind kind, SpotFacts spot) =>
        AdminAction.Create(AdminId, spot.Spot.Id, kind, Reason);

    /// <summary>Получатель назначения без действующей брони и занятого места.</summary>
    private static ActorState Idle(params UserTag[] tags) => new(TestUsers.Create(UserRole.Employee, tags), null, null);

    /// <summary>Проверяет, что свободное место закрывается и вместимость уменьшается.</summary>
    [Fact]
    public void FreeSpotIsClosed()
    {
        var spot = TestSpots.Free();

        var decision = _rules.PlanAvailability(Act(AdminActionKind.Close, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.Close, decision.Outcome);
        Assert.Equal([spot.Spot.Id], decision.SpotIds);
        Assert.Empty(decision.DisplacedBookingIds);
        Assert.Empty(decision.RecipientIds);
        Assert.Equal(Reason, decision.Reason);
        Assert.Null(decision.Denial);
        Assert.True(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что закрытие снимает скрытое закрепление брони и решение называет эту бронь.</summary>
    [Fact]
    public void ClosingHeldSpotDisplacesHold()
    {
        var bookingId = Guid.NewGuid();
        var spot = TestSpots.HeldBy(bookingId);

        var decision = _rules.PlanAvailability(Act(AdminActionKind.Close, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.Close, decision.Outcome);
        Assert.Equal([bookingId], decision.DisplacedBookingIds);
    }

    /// <summary>Проверяет, что занятое место закрывается без освобождения и вместимость не меняется: место в неё не входило.</summary>
    [Fact]
    public void OccupiedSpotIsClosedWithoutReducingCapacity()
    {
        var spot = TestSpots.Occupied();

        var decision = _rules.PlanAvailability(Act(AdminActionKind.Close, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.Close, decision.Outcome);
        Assert.Empty(decision.RecipientIds);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что закрытое место повторно закрыть нельзя: отказ «недопустимое действие».</summary>
    [Fact]
    public void ClosedSpotCannotBeClosedAgain()
    {
        foreach (var spot in new[] { TestSpots.Closed(), TestSpots.ClosedLater(), TestSpots.ClosedWhileOccupiedBy(Guid.NewGuid()) })
        {
            var decision = _rules.PlanAvailability(Act(AdminActionKind.Close, spot), spot);

            Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
            Assert.Equal(SpotRuleDenial.InvalidAction, decision.Denial);
            Assert.Equal([spot.Spot.Id], decision.SpotIds);
            Assert.False(decision.ReducesCapacity);
        }
    }

    /// <summary>Проверяет, что закрытое место открывается, в том числе закрытое без освобождения занятия.</summary>
    [Fact]
    public void ClosedSpotIsReopened()
    {
        foreach (var spot in new[] { TestSpots.Closed(), TestSpots.ClosedWhileOccupiedBy(Guid.NewGuid()) })
        {
            var decision = _rules.PlanAvailability(Act(AdminActionKind.Reopen, spot), spot);

            Assert.Equal(AdminCorrectionOutcome.Reopen, decision.Outcome);
            Assert.Equal([spot.Spot.Id], decision.SpotIds);
            Assert.Equal(Reason, decision.Reason);
            Assert.Empty(decision.DisplacedBookingIds);
            Assert.False(decision.ReducesCapacity);
        }
    }

    /// <summary>Проверяет, что открытое место открыть нельзя: отказ «недопустимое действие».</summary>
    [Fact]
    public void OpenSpotCannotBeReopened()
    {
        var spot = TestSpots.Free();

        var decision = _rules.PlanAvailability(Act(AdminActionKind.Reopen, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.InvalidAction, decision.Denial);
    }

    /// <summary>Проверяет, что закрытие и открытие не принимают другие действия администратора.</summary>
    [Theory]
    [InlineData(AdminActionKind.Release)]
    [InlineData(AdminActionKind.ReleaseWithoutAsking)]
    [InlineData(AdminActionKind.Assign)]
    public void AvailabilityRejectsOtherActions(AdminActionKind kind)
    {
        var spot = TestSpots.Free();

        var decision = _rules.PlanAvailability(Act(kind, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.InvalidAction, decision.Denial);
    }

    /// <summary>Проверяет, что освобождение с вопросом адресует вопрос владельцу, а место остаётся занятым до ответа.</summary>
    [Fact]
    public void ReleaseAsksOwner()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.AssignedTo(ownerId, Guid.NewGuid());

        var decision = _rules.PlanRelease(Act(AdminActionKind.Release, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.AskOwner, decision.Outcome);
        Assert.Equal([spot.Spot.Id], decision.SpotIds);
        Assert.Equal([ownerId], decision.RecipientIds);
        Assert.Empty(decision.CompletedBookingIds);
        Assert.Equal(Reason, decision.Reason);
        Assert.Null(decision.Denial);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что владельцу места «под вопросом» тоже можно задать вопрос администратора.</summary>
    [Fact]
    public void QuestionedSpotAsksOwner()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);

        var decision = _rules.PlanRelease(Act(AdminActionKind.Release, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.AskOwner, decision.Outcome);
        Assert.Equal([ownerId], decision.RecipientIds);
    }

    /// <summary>
    /// Проверяет, что освобождение без вопроса освобождает место, уведомляет владельца и называет назначенную бронь
    /// места: её завершает перераспределение, а не отмена.
    /// </summary>
    [Fact]
    public void ReleaseWithoutAskingReleasesSpotAndNamesAssignedBooking()
    {
        var ownerId = Guid.NewGuid();
        var bookingId = Guid.NewGuid();
        var spot = TestSpots.AssignedTo(ownerId, bookingId);

        var decision = _rules.PlanRelease(Act(AdminActionKind.ReleaseWithoutAsking, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.Release, decision.Outcome);
        Assert.Equal([spot.Spot.Id], decision.SpotIds);
        Assert.Equal([ownerId], decision.RecipientIds);
        Assert.Equal([bookingId], decision.CompletedBookingIds);
        Assert.Null(decision.CancelledBookingId);
        Assert.Equal(Reason, decision.Reason);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что освобождение без вопроса места, занятого без брони, не называет броней.</summary>
    [Fact]
    public void ReleaseWithoutAskingOfSpotWithoutBookingNamesNoBooking()
    {
        var spot = TestSpots.QuestionedFor(Guid.NewGuid());

        var decision = _rules.PlanRelease(Act(AdminActionKind.ReleaseWithoutAsking, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.Release, decision.Outcome);
        Assert.Empty(decision.CompletedBookingIds);
    }

    /// <summary>Проверяет, что незанятое место освободить нельзя ни с вопросом, ни без: отказ «недопустимое действие».</summary>
    [Theory]
    [InlineData(AdminActionKind.Release)]
    [InlineData(AdminActionKind.ReleaseWithoutAsking)]
    public void UnoccupiedSpotCannotBeReleased(AdminActionKind kind)
    {
        foreach (var spot in new[] { TestSpots.Free(), TestSpots.Closed(), TestSpots.Shared() })
        {
            var decision = _rules.PlanRelease(Act(kind, spot), spot);

            Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
            Assert.Equal(SpotRuleDenial.InvalidAction, decision.Denial);
            Assert.Empty(decision.RecipientIds);
        }
    }

    /// <summary>Проверяет, что освобождение занятого места, закрытого без освобождения, проходит как обычное.</summary>
    [Fact]
    public void SpotClosedWhileOccupiedIsReleased()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.ClosedWhileOccupiedBy(ownerId);

        var decision = _rules.PlanRelease(Act(AdminActionKind.ReleaseWithoutAsking, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.Release, decision.Outcome);
        Assert.Equal([ownerId], decision.RecipientIds);
    }

    /// <summary>Проверяет, что освобождение не принимает другие действия администратора.</summary>
    [Theory]
    [InlineData(AdminActionKind.Close)]
    [InlineData(AdminActionKind.Reopen)]
    [InlineData(AdminActionKind.Assign)]
    public void ReleaseRejectsOtherActions(AdminActionKind kind)
    {
        var spot = TestSpots.OccupiedBy(Guid.NewGuid());

        var decision = _rules.PlanRelease(Act(kind, spot), spot);

        Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.InvalidAction, decision.Denial);
    }

    /// <summary>Проверяет, что свободное подходящее место назначается сотруднику и вместимость уменьшается.</summary>
    [Fact]
    public void FreeSpotIsAssignedToEmployee()
    {
        var assignee = Idle();
        var spot = TestSpots.Free();

        var decision = _rules.PlanAssign(Act(AdminActionKind.Assign, spot), spot, assignee);

        Assert.Equal(AdminCorrectionOutcome.Assign, decision.Outcome);
        Assert.Equal([spot.Spot.Id], decision.SpotIds);
        Assert.Equal(assignee.User.Id, decision.AssigneeId);
        Assert.Empty(decision.DisplacedBookingIds);
        Assert.Null(decision.CancelledBookingId);
        Assert.Equal(Reason, decision.Reason);
        Assert.Null(decision.Denial);
        Assert.True(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что администратор может назначить место себе.</summary>
    [Fact]
    public void AdminAssignsSpotToSelf()
    {
        var admin = new ActorState(TestUsers.Create(UserRole.Admin), null, null);
        var spot = TestSpots.Free();

        var decision = _rules.PlanAssign(Act(AdminActionKind.Assign, spot), spot, admin);

        Assert.Equal(AdminCorrectionOutcome.Assign, decision.Outcome);
        Assert.Equal(admin.User.Id, decision.AssigneeId);
    }

    /// <summary>Проверяет, что назначение места, закреплённого за чужой бронью, снимает закрепление и называет эту бронь.</summary>
    [Fact]
    public void AssignDisplacesOtherHold()
    {
        var otherBookingId = Guid.NewGuid();
        var spot = TestSpots.HeldBy(otherBookingId);

        var decision = _rules.PlanAssign(Act(AdminActionKind.Assign, spot), spot, Idle());

        Assert.Equal(AdminCorrectionOutcome.Assign, decision.Outcome);
        Assert.Equal([otherBookingId], decision.DisplacedBookingIds);
    }

    /// <summary>
    /// Проверяет, что действующая бронь получателя назначению не мешает: администратор важнее, бронь отменяется,
    /// как при ручном «Занял» (решение пользователя 2026-12-07).
    /// </summary>
    [Fact]
    public void AssignCancelsAssigneeBooking()
    {
        var bookingId = Guid.NewGuid();
        var assignee = new ActorState(TestUsers.Create(), activeBookingId: bookingId, occupiedSpotId: null);
        var spot = TestSpots.Free();

        var decision = _rules.PlanAssign(Act(AdminActionKind.Assign, spot), spot, assignee);

        Assert.Equal(AdminCorrectionOutcome.Assign, decision.Outcome);
        Assert.Equal(bookingId, decision.CancelledBookingId);
        Assert.Empty(decision.DisplacedBookingIds);
    }

    /// <summary>Проверяет, что назначение места, закреплённого за бронью самого получателя, отменяет её без вытеснения.</summary>
    [Fact]
    public void AssignOfAssigneeHeldSpotCancelsBookingWithoutDisplacement()
    {
        var bookingId = Guid.NewGuid();
        var assignee = new ActorState(TestUsers.Create(), activeBookingId: bookingId, occupiedSpotId: null);
        var spot = TestSpots.HeldBy(bookingId);

        var decision = _rules.PlanAssign(Act(AdminActionKind.Assign, spot), spot, assignee);

        Assert.Equal(AdminCorrectionOutcome.Assign, decision.Outcome);
        Assert.Equal(bookingId, decision.CancelledBookingId);
        Assert.Empty(decision.DisplacedBookingIds);
    }

    /// <summary>Проверяет, что получателю, который уже занимает место, назначить другое нельзя, и его бронь не отменяется.</summary>
    [Fact]
    public void AssigneeAlreadyOccupyingIsDenied()
    {
        var assignee = new ActorState(TestUsers.Create(), activeBookingId: Guid.NewGuid(), occupiedSpotId: Guid.NewGuid());
        var spot = TestSpots.Free();

        var decision = _rules.PlanAssign(Act(AdminActionKind.Assign, spot), spot, assignee);

        Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.AlreadyOccupying, decision.Denial);
        Assert.Null(decision.CancelledBookingId);
        Assert.Null(decision.AssigneeId);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что назначить можно только место, входящее во вместимость: занятое, «под вопросом», закрытое и общее — нет.</summary>
    [Fact]
    public void UnavailableSpotIsNotAssigned()
    {
        foreach (var spot in new[] { TestSpots.Occupied(), TestSpots.Questioned(), TestSpots.Closed(), TestSpots.Shared() })
        {
            var decision = _rules.PlanAssign(Act(AdminActionKind.Assign, spot), spot, Idle());

            Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
            Assert.Equal(SpotRuleDenial.Unavailable, decision.Denial);
        }
    }

    /// <summary>Проверяет, что место для людей с инвалидностью не назначается получателю без метки инвалидности.</summary>
    [Fact]
    public void DisabilitySpotIsNotAssignedWithoutTag()
    {
        var spot = TestSpots.Free("A1", SpotTag.Invalid);

        var denied = _rules.PlanAssign(Act(AdminActionKind.Assign, spot), spot, Idle());
        var assigned = _rules.PlanAssign(Act(AdminActionKind.Assign, spot), spot, Idle(UserTag.Disability));

        Assert.Equal(SpotRuleDenial.MissingTag, denied.Denial);
        Assert.Equal(AdminCorrectionOutcome.Assign, assigned.Outcome);
    }

    /// <summary>Проверяет порядок причин: занятое получателем место — раньше недоступности, недоступность — раньше метки.</summary>
    [Fact]
    public void AssignDenialsAreOrdered()
    {
        var occupying = new ActorState(TestUsers.Create(), activeBookingId: null, occupiedSpotId: Guid.NewGuid());
        var occupied = TestSpots.Occupied();
        var closedDisabilitySpot = new SpotFacts(
            TestSpots.ParkingId,
            new ParkingSpot("A1", [SpotTag.Invalid], SpotStatus.Unavailable),
            heldBookingId: null);

        var first = _rules.PlanAssign(Act(AdminActionKind.Assign, occupied), occupied, occupying);
        var second = _rules.PlanAssign(Act(AdminActionKind.Assign, closedDisabilitySpot), closedDisabilitySpot, Idle());

        Assert.Equal(SpotRuleDenial.AlreadyOccupying, first.Denial);
        Assert.Equal(SpotRuleDenial.Unavailable, second.Denial);
    }

    /// <summary>Проверяет, что назначение не принимает другие действия администратора.</summary>
    [Theory]
    [InlineData(AdminActionKind.Close)]
    [InlineData(AdminActionKind.Reopen)]
    [InlineData(AdminActionKind.Release)]
    [InlineData(AdminActionKind.ReleaseWithoutAsking)]
    public void AssignRejectsOtherActions(AdminActionKind kind)
    {
        var spot = TestSpots.Free();

        var decision = _rules.PlanAssign(Act(kind, spot), spot, Idle());

        Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.InvalidAction, decision.Denial);
    }

    /// <summary>
    /// Проверяет, что «Освободить все» снимает занятия со всех занятых мест парковки, в том числе «под вопросом»
    /// и закрытых без освобождения, и называет каждого, чьё занятие снято; свободные, закрытые и общие места не трогает.
    /// </summary>
    [Fact]
    public void ReleaseAllReleasesOccupiedSpotsOfParking()
    {
        var (firstId, secondId, thirdId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var occupied = TestSpots.OccupiedBy(firstId, "A1");
        var questioned = TestSpots.QuestionedFor(secondId, "A2");
        var closedWhileOccupied = TestSpots.ClosedWhileOccupiedBy(thirdId, "A3");
        SpotFacts[] spots =
        [
            TestSpots.Free("B1"), occupied, TestSpots.HeldBy(Guid.NewGuid(), "B2"), questioned,
            TestSpots.Closed("B3"), TestSpots.Shared("B4"), closedWhileOccupied
        ];

        var decision = _rules.PlanReleaseAll(TestSpots.ParkingId, Reason, spots);

        Assert.Equal(AdminCorrectionOutcome.ReleaseAll, decision.Outcome);
        Assert.Equal([occupied.Spot.Id, questioned.Spot.Id, closedWhileOccupied.Spot.Id], decision.SpotIds);
        Assert.Equal([firstId, secondId, thirdId], decision.RecipientIds);
        Assert.Empty(decision.DisplacedBookingIds);
        Assert.Equal(Reason, decision.Reason);
        Assert.Null(decision.Denial);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что «Освободить все» не трогает занятые места другой парковки.</summary>
    [Fact]
    public void ReleaseAllIgnoresOtherParking()
    {
        var otherParkingSpot = new ParkingSpot("C1");
        otherParkingSpot.Occupy(Guid.NewGuid(), TestSpots.OccupiedAt, []);
        var own = TestSpots.OccupiedBy(Guid.NewGuid());

        var decision = _rules.PlanReleaseAll(
            TestSpots.ParkingId,
            Reason,
            [new SpotFacts(Guid.NewGuid(), otherParkingSpot, heldBookingId: null), own]);

        Assert.Equal([own.Spot.Id], decision.SpotIds);
    }

    /// <summary>
    /// Проверяет, что «Освободить все» брони не отменяет, а называет назначенные брони снятых мест: их завершает
    /// перераспределение, как при обычном освобождении места.
    /// </summary>
    [Fact]
    public void ReleaseAllNamesAssignedBookingsWithoutCancelling()
    {
        var bookingId = Guid.NewGuid();
        SpotFacts[] spots =
        [
            TestSpots.AssignedTo(Guid.NewGuid(), bookingId, "A1"),
            TestSpots.OccupiedBy(Guid.NewGuid(), "A2"),
            TestSpots.HeldBy(Guid.NewGuid(), "A3")
        ];

        var decision = _rules.PlanReleaseAll(TestSpots.ParkingId, Reason, spots);

        Assert.Equal([bookingId], decision.CompletedBookingIds);
        Assert.Null(decision.CancelledBookingId);
        Assert.Empty(decision.DisplacedBookingIds);
    }

    /// <summary>Проверяет, что «Освободить все» на парковке без занятых мест ничего не снимает и никого не называет.</summary>
    [Fact]
    public void ReleaseAllWithoutOccupiedSpotsReleasesNothing()
    {
        var decision = _rules.PlanReleaseAll(TestSpots.ParkingId, Reason, [TestSpots.Free(), TestSpots.Closed("A2")]);

        Assert.Equal(AdminCorrectionOutcome.ReleaseAll, decision.Outcome);
        Assert.Empty(decision.SpotIds);
        Assert.Empty(decision.RecipientIds);
        Assert.Empty(decision.CompletedBookingIds);
    }

    /// <summary>Проверяет, что «Освободить все» без причины не выполняется: отказ «недопустимое действие».</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ReleaseAllWithoutReasonIsDenied(string? reason)
    {
        var decision = _rules.PlanReleaseAll(TestSpots.ParkingId, reason, [TestSpots.OccupiedBy(Guid.NewGuid())]);

        Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.InvalidAction, decision.Denial);
        Assert.Empty(decision.SpotIds);
        Assert.Empty(decision.RecipientIds);
    }

    /// <summary>Проверяет, что действие над другим местом — несогласованные факты, а не отказ администратору.</summary>
    [Fact]
    public void ActionForOtherSpotIsRejected()
    {
        var spot = TestSpots.OccupiedBy(Guid.NewGuid());
        var other = TestSpots.Free("A2");

        Assert.Throws<ArgumentException>(() => _rules.PlanAvailability(Act(AdminActionKind.Close, other), spot));
        Assert.Throws<ArgumentException>(() => _rules.PlanRelease(Act(AdminActionKind.Release, other), spot));
        Assert.Throws<ArgumentException>(() => _rules.PlanAssign(Act(AdminActionKind.Assign, spot), other, Idle()));
    }

    /// <summary>Проверяет, что правила требуют входные данные и парковку.</summary>
    [Fact]
    public void NullArgumentsAreRejected()
    {
        var spot = TestSpots.Free();
        var action = Act(AdminActionKind.Close, spot);

        Assert.Throws<ArgumentNullException>(() => _rules.PlanAvailability(null!, spot));
        Assert.Throws<ArgumentNullException>(() => _rules.PlanAvailability(action, null!));
        Assert.Throws<ArgumentNullException>(() => _rules.PlanRelease(null!, spot));
        Assert.Throws<ArgumentNullException>(() => _rules.PlanRelease(action, null!));
        Assert.Throws<ArgumentNullException>(() => _rules.PlanAssign(null!, spot, Idle()));
        Assert.Throws<ArgumentNullException>(() => _rules.PlanAssign(action, null!, Idle()));
        Assert.Throws<ArgumentNullException>(() => _rules.PlanAssign(action, spot, null!));
        Assert.Throws<ArgumentNullException>(() => _rules.PlanReleaseAll(TestSpots.ParkingId, Reason, null!));
        Assert.Throws<ArgumentException>(() => _rules.PlanReleaseAll(Guid.Empty, Reason, [spot]));
    }
}
