using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;
using static ParkMark.BusinessLogic.Tests.Bookings.TestBookings;

namespace ParkMark.BusinessLogic.Tests.Bookings;

/// <summary>Проверяет перераспределение и завершение броней после изменения мест через контракт <see cref="IBookingSpotChangeRules"/>.</summary>
public sealed class BookingSpotChangeRulesTests
{
    private readonly IBookingSpotChangeRules _rules = BusinessLogicServices.Get<IBookingSpotChangeRules>();

    /// <summary>Изменение места не сняло ни одного закрепления.</summary>
    private static readonly IReadOnlySet<Guid> NoneDisplaced = new HashSet<Guid>();

    /// <summary>Брони, чьё закрепление сняло изменение места.</summary>
    private static IReadOnlySet<Guid> Displaced(params WaitingBooking[] bookings) =>
        bookings.Select(waiting => waiting.Booking.Id).ToHashSet();

    // ---------- Отмена броней без вместимости ----------

    /// <summary>
    /// Проверяет, что «Занял» на единственном подходящем месте, закреплённом за бронью, отменяет эту бронь «Мест нет»:
    /// у владельца N = 0, поэтому бронь не уходит в виртуальную очередь.
    /// </summary>
    [Fact]
    public void ManualOccupyOfOnlySpotCancelsDisplacedBookingWithNoSpots()
    {
        var (displaced, spot) = HeldOn(Employee(), id => TestSpots.Occupied("A1", id));

        var plan = _rules.Rebalance(Snapshot([spot], [displaced]), Displaced(displaced), RebalanceTrigger.ManualOccupy, Now);

        var decision = Assert.Single(plan);
        AssertCancelledWithNoSpots(displaced, decision);
    }

    /// <summary>Проверяет, что закрытие единственного подходящего места отменяет «Мест нет» и бронь без закрепления.</summary>
    [Fact]
    public void ClosingLastSpotCancelsEveryBookingWhoseOwnerHasNoCapacity()
    {
        var (displaced, closed) = HeldOn(Employee(), id => TestSpots.ClosedLater("A1", id));
        var queued = VirtualOf(Employee());

        var plan = _rules.Rebalance(
            Snapshot([closed], [displaced, queued]), Displaced(displaced), RebalanceTrigger.SpotStateChanged, Now);

        Assert.Equal(2, plan.Count);
        AssertCancelledWithNoSpots(displaced, Assert.Single(plan, d => d.BookingId == displaced.Booking.Id));
        AssertCancelledWithNoSpots(queued, Assert.Single(plan, d => d.BookingId == queued.Booking.Id));
    }

    /// <summary>
    /// Проверяет, что место, закреплённое за другой бронью, остаётся во вместимости владельца: его виртуальная бронь
    /// не отменяется.
    /// </summary>
    [Fact]
    public void SpotHeldByAnotherBookingKeepsOwnerCapacity()
    {
        var (holder, held) = HeldOn(Employee(), id => TestSpots.HeldBy(id, "A1"));
        var queued = VirtualOf(Employee());

        var plan = _rules.Rebalance(
            Snapshot([held, TestSpots.Occupied("A2")], [holder, queued]), NoneDisplaced, RebalanceTrigger.ManualOccupy, Now);

        Assert.Empty(plan);
    }

    /// <summary>
    /// Проверяет, что вместимость считается по меткам владельца: место для людей с инвалидностью не спасает бронь
    /// сотрудника без метки.
    /// </summary>
    [Fact]
    public void CapacityIsCountedByOwnerTags()
    {
        var (displaced, occupied) = HeldOn(Employee(), id => TestSpots.Occupied("A1", id));
        var disabilitySpot = TestSpots.Free("A2", SpotTag.Invalid);

        var plan = _rules.Rebalance(
            Snapshot([occupied, disabilitySpot], [displaced]), Displaced(displaced), RebalanceTrigger.ManualOccupy, Now);

        AssertCancelledWithNoSpots(displaced, Assert.Single(plan));
    }

    // ---------- Замена вытесненного закрепления ----------

    /// <summary>Проверяет, что вытесненное «Занял» закрепление заменяется свободным незакреплённым местом.</summary>
    [Fact]
    public void ManualOccupyReholdsDisplacedBookingOnFreeSpot()
    {
        var (displaced, occupied) = HeldOn(Employee(), id => TestSpots.Occupied("A1", id));
        var free = TestSpots.Free("A2");

        var plan = _rules.Rebalance(
            Snapshot([occupied, free], [displaced]), Displaced(displaced), RebalanceTrigger.ManualOccupy, Now);

        var decision = Assert.Single(plan);
        Assert.Equal(BookingRuleOutcome.Rehold, decision.Outcome);
        Assert.Equal(displaced.Booking.Id, decision.BookingId);
        Assert.Equal(free.Spot.Id, decision.SpotId);
        Assert.Null(decision.NextCheckAt);
        Assert.Null(decision.EndReason);
        Assert.Null(decision.Rejection);
    }

    /// <summary>Проверяет, что новое закрепление выбирается по приоритету мест: владельцу с электромобилем — зарядное.</summary>
    [Fact]
    public void DisplacedBookingIsReheldBySpotPriority()
    {
        var (displaced, occupied) = HeldOn(Employee(UserTag.ElectricVehicle), id => TestSpots.Occupied("A1", id));
        var charging = TestSpots.Free("A3", SpotTag.ElectricVehicleCharging);
        var regular = TestSpots.WithLowerIdThan(charging, () => TestSpots.Free("A2"));

        var plan = _rules.Rebalance(
            Snapshot([occupied, regular, charging], [displaced]), Displaced(displaced), RebalanceTrigger.ManualOccupy, Now);

        var decision = Assert.Single(plan);
        Assert.Equal(BookingRuleOutcome.Rehold, decision.Outcome);
        Assert.Equal(charging.Spot.Id, decision.SpotId);
    }

    /// <summary>Проверяет, что закрытие места с закреплением переносит закрепление брони на свободное место.</summary>
    [Fact]
    public void ClosingHeldSpotReholdsDisplacedBooking()
    {
        var (displaced, closed) = HeldOn(Employee(), id => TestSpots.ClosedLater("A1", id));
        var free = TestSpots.Free("A2");

        var plan = _rules.Rebalance(
            Snapshot([closed, free], [displaced]), Displaced(displaced), RebalanceTrigger.SpotStateChanged, Now);

        var decision = Assert.Single(plan);
        Assert.Equal(BookingRuleOutcome.Rehold, decision.Outcome);
        Assert.Equal(displaced.Booking.Id, decision.BookingId);
        Assert.Equal(free.Spot.Id, decision.SpotId);
    }

    /// <summary>
    /// Проверяет, что без свободного незакреплённого места вытесненная бронь уходит в виртуальную очередь: место,
    /// закреплённое за другой бронью, даёт владельцу вместимость, но не выдаётся ему.
    /// </summary>
    [Fact]
    public void DisplacedBookingMovesToVirtualQueueWhenEveryFreeSpotIsHeld()
    {
        var (displaced, occupied) = HeldOn(Employee(), id => TestSpots.Occupied("A1", id));
        var (holder, held) = HeldOn(Employee(), id => TestSpots.HeldBy(id, "A2"));

        var plan = _rules.Rebalance(
            Snapshot([occupied, held], [displaced, holder]), Displaced(displaced), RebalanceTrigger.ManualOccupy, Now);

        var decision = Assert.Single(plan);
        Assert.Equal(BookingRuleOutcome.MoveToVirtual, decision.Outcome);
        Assert.Equal(displaced.Booking.Id, decision.BookingId);
        Assert.Null(decision.SpotId);
        Assert.Null(decision.NextCheckAt);
        Assert.Null(decision.EndReason);
    }

    /// <summary>
    /// Проверяет, что вытесненная бронь получает место раньше виртуальной очереди: при закрытии единственное свободное
    /// место достаётся ей, хотя виртуальная бронь создана раньше.
    /// </summary>
    [Fact]
    public void DisplacedBookingIsServedBeforeVirtualQueue()
    {
        var queued = VirtualOf(Employee());
        var owner = Employee();
        var (displaced, closed) = HeldOn(owner, id => TestSpots.ClosedLater("A1", id));
        var free = TestSpots.Free("A2");

        var plan = _rules.Rebalance(
            Snapshot([closed, free], [queued, displaced]), Displaced(displaced), RebalanceTrigger.SpotStateChanged, Now);

        var decision = Assert.Single(plan);
        Assert.Equal(BookingRuleOutcome.Rehold, decision.Outcome);
        Assert.Equal(displaced.Booking.Id, decision.BookingId);
        Assert.Equal(free.Spot.Id, decision.SpotId);
    }

    /// <summary>
    /// Проверяет, что одно место не выдаётся двум броням: из двух вытесненных броней единственное свободное место
    /// получает созданная раньше, вторая уходит в виртуальную очередь.
    /// </summary>
    [Fact]
    public void PlanGivesOneSpotToOneBookingOnly()
    {
        var earlier = VirtualOf(Employee());
        var later = VirtualAfter(earlier, Employee());
        var (first, firstSpot) = Rehome(earlier, id => TestSpots.Occupied("A1", id));
        var (second, secondSpot) = Rehome(later, id => TestSpots.Occupied("A2", id));
        var free = TestSpots.Free("A3");
        var (holder, held) = HeldOn(Employee(), id => TestSpots.HeldBy(id, "A4"));

        var plan = _rules.Rebalance(
            Snapshot([firstSpot, secondSpot, free, held], [second, first, holder]),
            Displaced(first, second),
            RebalanceTrigger.ManualOccupy,
            Now);

        Assert.Equal(2, plan.Count);
        var reheld = Assert.Single(plan, d => d.Outcome == BookingRuleOutcome.Rehold);
        Assert.Equal(first.Booking.Id, reheld.BookingId);
        Assert.Equal(free.Spot.Id, reheld.SpotId);
        var moved = Assert.Single(plan, d => d.Outcome == BookingRuleOutcome.MoveToVirtual);
        Assert.Equal(second.Booking.Id, moved.BookingId);
    }

    // ---------- Продвижение виртуальной очереди ----------

    /// <summary>
    /// Проверяет, что освобождение места продвигает очередь: место получает первая виртуальная бронь по времени
    /// создания, хотя у второй идентификатор меньше.
    /// </summary>
    [Fact]
    public void ReleasedSpotGoesToFirstVirtualBookingInQueue()
    {
        var first = VirtualOf(Employee());
        var second = VirtualAfter(first, Employee());
        var released = TestSpots.Free("A1");

        var plan = _rules.Rebalance(
            Snapshot([released], [second, first]), NoneDisplaced, RebalanceTrigger.SpotStateChanged, Now);

        var decision = Assert.Single(plan);
        Assert.Equal(BookingRuleOutcome.Rehold, decision.Outcome);
        Assert.Equal(first.Booking.Id, decision.BookingId);
        Assert.Equal(released.Spot.Id, decision.SpotId);
        Assert.Null(decision.NextCheckAt);
    }

    /// <summary>
    /// Проверяет, что виртуальная бронь, владельцу которой место не подходит, пропускается: место для людей
    /// с инвалидностью получает следующая подходящая бронь.
    /// </summary>
    [Fact]
    public void QueuePromotionSkipsBookingWhoseOwnerCannotUseSpot()
    {
        var (holder, held) = HeldOn(Employee(), id => TestSpots.HeldBy(id, "A2"));
        var first = VirtualOf(Employee());
        var second = VirtualAfter(first, Employee(UserTag.Disability));
        var released = TestSpots.Free("A1", SpotTag.Invalid);

        var plan = _rules.Rebalance(
            Snapshot([released, held], [holder, first, second]), NoneDisplaced, RebalanceTrigger.SpotStateChanged, Now);

        var decision = Assert.Single(plan);
        Assert.Equal(BookingRuleOutcome.Rehold, decision.Outcome);
        Assert.Equal(second.Booking.Id, decision.BookingId);
        Assert.Equal(released.Spot.Id, decision.SpotId);
    }

    /// <summary>
    /// Проверяет, что несколько освободившихся мест («Освободить все») получают первые брони очереди — по одному
    /// разному месту на бронь; остальные остаются в очереди.
    /// </summary>
    [Fact]
    public void SeveralReleasedSpotsGoToQueueInOrderOneSpotEach()
    {
        var first = VirtualOf(Employee());
        var second = VirtualAfter(first, Employee());
        var third = VirtualAfter(second, Employee());
        var spotA = TestSpots.Free("A1");
        var spotB = TestSpots.Free("A2");

        var plan = _rules.Rebalance(
            Snapshot([spotA, spotB], [third, second, first]), NoneDisplaced, RebalanceTrigger.SpotStateChanged, Now);

        Assert.Equal(2, plan.Count);
        Assert.All(plan, decision => Assert.Equal(BookingRuleOutcome.Rehold, decision.Outcome));
        Assert.Equal(
            new[] { first.Booking.Id, second.Booking.Id }.Order(),
            plan.Select(decision => decision.BookingId!.Value).Order());
        Assert.Equal(
            new[] { spotA.Spot.Id, spotB.Spot.Id }.Order(),
            plan.Select(decision => decision.SpotId!.Value).Order());
    }

    /// <summary>Проверяет, что открытие закрытого места тоже продвигает очередь.</summary>
    [Fact]
    public void ReopenedSpotGoesToVirtualQueue()
    {
        var (holder, held) = HeldOn(Employee(), id => TestSpots.HeldBy(id, "A2"));
        var queued = VirtualOf(Employee());
        var reopened = TestSpots.Free("A1");

        var plan = _rules.Rebalance(
            Snapshot([reopened, held], [holder, queued]), NoneDisplaced, RebalanceTrigger.SpotStateChanged, Now);

        var decision = Assert.Single(plan);
        Assert.Equal(BookingRuleOutcome.Rehold, decision.Outcome);
        Assert.Equal(queued.Booking.Id, decision.BookingId);
        Assert.Equal(reopened.Spot.Id, decision.SpotId);
    }

    /// <summary>Проверяет, что место, закреплённое за другой бронью, в очередь не выдаётся.</summary>
    [Fact]
    public void QueuePromotionDoesNotTakeSpotHeldByAnotherBooking()
    {
        var (holder, held) = HeldOn(Employee(), id => TestSpots.HeldBy(id, "A1"));
        var queued = VirtualOf(Employee());

        var plan = _rules.Rebalance(Snapshot([held], [holder, queued]), NoneDisplaced, RebalanceTrigger.SpotStateChanged, Now);

        Assert.Empty(plan);
    }

    /// <summary>Проверяет, что ручное занятие очередь не продвигает: свободных мест от него не прибавилось.</summary>
    [Fact]
    public void ManualOccupyDoesNotPromoteQueue()
    {
        var queued = VirtualOf(Employee());

        var plan = _rules.Rebalance(
            Snapshot([TestSpots.Free("A1"), TestSpots.Occupied("A2")], [queued]),
            NoneDisplaced,
            RebalanceTrigger.ManualOccupy,
            Now);

        Assert.Empty(plan);
    }

    /// <summary>
    /// Проверяет, что после отмены или истечения брони с закреплением освободившееся закрепление получает очередь,
    /// а брони без вместимости не отменяются: этот повод вместимость не уменьшает.
    /// </summary>
    [Fact]
    public void HoldReleasedOnlyPromotesQueue()
    {
        var withoutCapacity = VirtualOf(Employee());
        var queued = VirtualAfter(withoutCapacity, Employee(UserTag.Disability));
        var releasedHold = TestSpots.Free("A1", SpotTag.Invalid);

        var plan = _rules.Rebalance(
            Snapshot([releasedHold], [withoutCapacity, queued]), NoneDisplaced, RebalanceTrigger.HoldReleased, Now);

        var decision = Assert.Single(plan);
        Assert.Equal(BookingRuleOutcome.Rehold, decision.Outcome);
        Assert.Equal(queued.Booking.Id, decision.BookingId);
        Assert.Equal(releasedHold.Spot.Id, decision.SpotId);
    }

    /// <summary>Проверяет, что тот же снимок при изменении места отменяет бронь без вместимости и продвигает очередь.</summary>
    [Fact]
    public void SpotStateChangedCancelsWithoutCapacityThenPromotesQueue()
    {
        var withoutCapacity = VirtualOf(Employee());
        var queued = VirtualAfter(withoutCapacity, Employee(UserTag.Disability));
        var released = TestSpots.Free("A1", SpotTag.Invalid);

        var plan = _rules.Rebalance(
            Snapshot([released], [withoutCapacity, queued]), NoneDisplaced, RebalanceTrigger.SpotStateChanged, Now);

        Assert.Equal(2, plan.Count);
        AssertCancelledWithNoSpots(withoutCapacity, Assert.Single(plan, d => d.BookingId == withoutCapacity.Booking.Id));
        var reheld = Assert.Single(plan, d => d.BookingId == queued.Booking.Id);
        Assert.Equal(BookingRuleOutcome.Rehold, reheld.Outcome);
        Assert.Equal(released.Spot.Id, reheld.SpotId);
    }

    /// <summary>Проверяет, что без изменений для броней план пуст.</summary>
    [Fact]
    public void NothingToChangeGivesEmptyPlan()
    {
        var (holder, held) = HeldOn(Employee(), id => TestSpots.HeldBy(id, "A1"));

        var plan = _rules.Rebalance(Snapshot([held, TestSpots.Free("A2")], [holder]), NoneDisplaced,
            RebalanceTrigger.SpotStateChanged, Now);

        Assert.Empty(plan);
    }

    // ---------- Защита входных данных ----------

    /// <summary>Проверяет, что вытесненная бронь должна быть среди ожидающих броней снимка.</summary>
    [Fact]
    public void DisplacedBookingOutsideSnapshotIsRejected()
    {
        var unknown = new HashSet<Guid> { Guid.NewGuid() };

        Assert.Throws<ArgumentException>(() =>
            _rules.Rebalance(Snapshot([TestSpots.Free()]), unknown, RebalanceTrigger.ManualOccupy, Now));
    }

    /// <summary>Проверяет, что повод «закрепление снято отменой или истечением» не принимает вытесненных броней.</summary>
    [Fact]
    public void HoldReleasedWithDisplacedBookingsIsRejected()
    {
        var (displaced, occupied) = HeldOn(Employee(), id => TestSpots.Occupied("A1", id));

        Assert.Throws<ArgumentException>(() => _rules.Rebalance(
            Snapshot([occupied, TestSpots.Free("A2")], [displaced]), Displaced(displaced), RebalanceTrigger.HoldReleased, Now));
    }

    /// <summary>Проверяет, что снимок уже окончившегося дня парковки не перераспределяется.</summary>
    [Fact]
    public void RebalanceAfterMidnightIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _rules.Rebalance(
            Snapshot([TestSpots.Free()]), NoneDisplaced, RebalanceTrigger.SpotStateChanged, Midnight));
    }

    /// <summary>Проверяет, что неизвестный повод перераспределения отклоняется.</summary>
    [Fact]
    public void UnknownTriggerIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _rules.Rebalance(
            Snapshot([TestSpots.Free()]), NoneDisplaced, (RebalanceTrigger)42, Now));
    }

    /// <summary>Проверяет, что перераспределение требует снимок и набор вытесненных броней.</summary>
    [Fact]
    public void RebalanceRequiresStateAndDisplacedSet()
    {
        Assert.Throws<ArgumentNullException>(() =>
            _rules.Rebalance(null!, NoneDisplaced, RebalanceTrigger.SpotStateChanged, Now));
        Assert.Throws<ArgumentNullException>(() =>
            _rules.Rebalance(Snapshot([]), null!, RebalanceTrigger.SpotStateChanged, Now));
    }

    // ---------- Завершение назначенной брони ----------

    /// <summary>Проверяет, что освобождение места назначенной брони завершает её — это не отмена.</summary>
    [Fact]
    public void ReleasingAssignedSpotCompletesBooking()
    {
        var booking = Assigned(Employee(), Guid.NewGuid());

        var decision = _rules.OnSpotReleased(booking);

        Assert.Equal(BookingRuleOutcome.Complete, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Null(decision.EndReason);
        Assert.Null(decision.Rejection);
        Assert.Null(decision.NextCheckAt);
    }

    /// <summary>
    /// Проверяет, что «Освободить все» завершает назначенную бронь снятого места так же, как обычное освобождение:
    /// координация передаёт брони из <see cref="AdminCorrectionDecision.CompletedBookingIds"/>.
    /// </summary>
    [Fact]
    public void ReleaseAllCompletesAssignedBookingOfClearedSpot()
    {
        var owner = Employee();
        var booking = Assigned(owner, Guid.NewGuid());
        var spot = TestSpots.AssignedTo(owner.Id, booking.Id);
        var releaseAll = BusinessLogicServices.Get<IAdminSpotRules>()
            .PlanReleaseAll(TestSpots.ParkingId, "Конец смены", [spot]);

        var completedId = Assert.Single(releaseAll.CompletedBookingIds);
        var decision = _rules.OnSpotReleased(booking);

        Assert.Equal(booking.Id, completedId);
        Assert.Equal(BookingRuleOutcome.Complete, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
    }

    /// <summary>Проверяет, что повтор для уже завершённой брони ничего не меняет.</summary>
    [Fact]
    public void ReleasingSpotOfCompletedBookingChangesNothing()
    {
        var booking = Completed(Employee(), Guid.NewGuid());

        var decision = _rules.OnSpotReleased(booking);

        Assert.Equal(BookingRuleOutcome.NoChange, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
    }

    /// <summary>Проверяет, что бронь, которая не назначена, освобождением места не завершается.</summary>
    [Theory]
    [InlineData(BookingStatus.Active)]
    [InlineData(BookingStatus.ExtensionOffered)]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Expired)]
    public void ReleasingSpotDoesNotCompleteBookingThatIsNotAssigned(BookingStatus status)
    {
        var owner = Employee();
        var booking = status switch
        {
            BookingStatus.Active => Waiting(owner),
            BookingStatus.ExtensionOffered => Offered(owner),
            _ => Ended(owner, status)
        };

        var decision = _rules.OnSpotReleased(booking);

        Assert.Equal(BookingRuleOutcome.NoChange, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
    }

    /// <summary>Проверяет, что завершение требует бронь.</summary>
    [Fact]
    public void OnSpotReleasedRequiresBooking()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.OnSpotReleased(null!));
    }

    /// <summary>Закрепляет виртуальную бронь за местом, которое строит <paramref name="spotFor"/>.</summary>
    private static (WaitingBooking Waiting, SpotFacts Spot) Rehome(WaitingBooking waiting, Func<Guid, SpotFacts> spotFor)
    {
        var spot = spotFor(waiting.Booking.Id);
        waiting.Booking.HoldSpot(spot.Spot.Id);
        return (waiting, spot);
    }

    private static void AssertCancelledWithNoSpots(WaitingBooking expected, BookingDecision decision)
    {
        Assert.Equal(BookingRuleOutcome.Cancel, decision.Outcome);
        Assert.Equal(expected.Booking.Id, decision.BookingId);
        Assert.Equal(BookingEndReason.NoSpots, decision.EndReason);
        Assert.Null(decision.SpotId);
    }
}
