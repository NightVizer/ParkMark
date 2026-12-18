using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;
using static ParkMark.BusinessLogic.Tests.Bookings.TestBookings;

namespace ParkMark.BusinessLogic.Tests.Bookings;

/// <summary>Проверяет жизненный цикл брони через контракт <see cref="IBookingRules"/>.</summary>
public sealed class BookingRulesTests
{
    private readonly IBookingRules _rules = BusinessLogicServices.Get<IBookingRules>();

    /// <summary>Срок первого часа для брони, созданной в <see cref="TestBookings.Now"/>.</summary>
    private static readonly DateTimeOffset FirstDue = new(2026, 12, 7, 11, 0, 0, TimeSpan.Zero);

    /// <summary>Конец окна ответа после срока первого часа: через 10 минут.</summary>
    private static readonly DateTimeOffset WindowEnd = new(2026, 12, 7, 11, 10, 0, TimeSpan.Zero);

    /// <summary>Срок продления при ответе в 11:02: через час от ответа.</summary>
    private static readonly DateTimeOffset ExtendedDue = new(2026, 12, 7, 12, 2, 0, TimeSpan.Zero);

    /// <summary>Сотрудник без действующей брони и занятого места.</summary>
    private static ActorState Idle(User user) => new(user, null, null);

    // ---------- Создание ----------

    /// <summary>Проверяет, что бронь принимается со скрытым закреплением свободного места и сроком через час.</summary>
    [Fact]
    public void CreateHoldsFreeSpotWithFirstDeadlineInAnHour()
    {
        var free = TestSpots.Free();

        var decision = _rules.Create(Idle(Employee()), Snapshot([free]), Now);

        Assert.Equal(BookingRuleOutcome.CreateHeld, decision.Outcome);
        Assert.Equal(free.Spot.Id, decision.SpotId);
        Assert.Equal(FirstDue, decision.NextCheckAt);
        Assert.Null(decision.BookingId);
        Assert.Null(decision.Rejection);
        Assert.Null(decision.EndReason);
    }

    /// <summary>Проверяет, что срок первого часа не выходит за полночь парковки.</summary>
    [Fact]
    public void CreateCapsFirstDeadlineAtMidnight()
    {
        var lateEvening = new DateTimeOffset(2026, 12, 7, 23, 30, 0, TimeSpan.Zero);

        var decision = _rules.Create(Idle(Employee()), Snapshot([TestSpots.Free()]), lateEvening);

        Assert.Equal(BookingRuleOutcome.CreateHeld, decision.Outcome);
        Assert.Equal(Midnight, decision.NextCheckAt);
    }

    /// <summary>Проверяет, что место выбирается по приоритету: пользователю с меткой инвалидности — место для людей с инвалидностью.</summary>
    [Fact]
    public void CreateHoldsSpotByPriority()
    {
        var disabilitySpot = TestSpots.Free("A2", SpotTag.Invalid);
        var regular = TestSpots.WithLowerIdThan(disabilitySpot, () => TestSpots.Free("A1"));

        var decision = _rules.Create(Idle(Employee(UserTag.Disability)), Snapshot([regular, disabilitySpot]), Now);

        Assert.Equal(BookingRuleOutcome.CreateHeld, decision.Outcome);
        Assert.Equal(disabilitySpot.Spot.Id, decision.SpotId);
    }

    /// <summary>Проверяет, что без свободного незакреплённого места бронь принимается в виртуальную очередь.</summary>
    [Fact]
    public void CreateGoesVirtualWhenEveryFreeSpotIsHeld()
    {
        var (other, heldSpot) = OtherHeld();

        var decision = _rules.Create(Idle(Employee()), Snapshot([heldSpot], [other]), Now);

        Assert.Equal(BookingRuleOutcome.CreateVirtual, decision.Outcome);
        Assert.Null(decision.SpotId);
        Assert.Equal(FirstDue, decision.NextCheckAt);
        Assert.Null(decision.BookingId);
    }

    /// <summary>Проверяет, что без вместимости бронь не принимается: «Мест нет».</summary>
    [Fact]
    public void CreateWithoutCapacityIsDeniedWithNoSpots()
    {
        var spots = new[] { TestSpots.Occupied("A1"), TestSpots.Closed("A2"), TestSpots.Shared("A3") };

        var decision = _rules.Create(Idle(Employee()), Snapshot(spots), Now);

        AssertDenied(BookingRejection.NoSpots, decision);
        Assert.Null(decision.BookingId);
    }

    /// <summary>Проверяет, что место для людей с инвалидностью не даёт вместимости сотруднику без метки: «Мест нет».</summary>
    [Fact]
    public void CreateWithOnlyDisabilitySpotIsDeniedForUserWithoutTag()
    {
        var decision = _rules.Create(Idle(Employee()), Snapshot([TestSpots.Free("A1", SpotTag.Invalid)]), Now);

        AssertDenied(BookingRejection.NoSpots, decision);
    }

    /// <summary>Проверяет, что сотрудник с действующей бронью не может создать вторую.</summary>
    [Fact]
    public void CreateWithActiveBookingIsDenied()
    {
        var actor = new ActorState(Employee(), Guid.NewGuid(), null);

        var decision = _rules.Create(actor, Snapshot([TestSpots.Free()]), Now);

        AssertDenied(BookingRejection.AlreadyActive, decision);
        Assert.Null(decision.BookingId);
    }

    /// <summary>Проверяет, что сотрудник, который уже занимает место, не может создать бронь.</summary>
    [Fact]
    public void CreateWhileOccupyingSpotIsDenied()
    {
        var user = Employee();
        var own = TestSpots.OccupiedBy(user.Id, "A1");
        var actor = new ActorState(user, null, own.Spot.Id);

        var decision = _rules.Create(actor, Snapshot([own, TestSpots.Free("A2")]), Now);

        AssertDenied(BookingRejection.AlreadyOccupying, decision);
    }

    /// <summary>Проверяет, что в виртуальную очередь принимается не больше пяти броней.</summary>
    [Theory]
    [InlineData(4, BookingRuleOutcome.CreateVirtual)]
    [InlineData(5, BookingRuleOutcome.Denied)]
    public void VirtualQueueTakesAtMostFiveBookings(int virtualCount, BookingRuleOutcome expected)
    {
        var (other, heldSpot) = OtherHeld();
        var waiting = OthersVirtual(virtualCount).Append(other).ToList();

        var decision = _rules.Create(Idle(Employee()), Snapshot([heldSpot], waiting), Now);

        Assert.Equal(expected, decision.Outcome);
        if (expected == BookingRuleOutcome.Denied)
            Assert.Equal(BookingRejection.NoSpots, decision.Rejection);
    }

    /// <summary>
    /// Проверяет личный лимит: действующих предварительных броней парковки должно быть меньше N + 5, даже если
    /// свободное незакреплённое место есть.
    /// </summary>
    [Theory]
    [InlineData(5, BookingRuleOutcome.CreateHeld)]
    [InlineData(6, BookingRuleOutcome.Denied)]
    public void PersonalLimitIsCapacityPlusFive(int virtualCount, BookingRuleOutcome expected)
    {
        var (other, heldSpot) = OtherHeld("O1");
        var free = TestSpots.Free("A1");
        var waiting = OthersVirtual(virtualCount).Append(other).ToList();

        var decision = _rules.Create(Idle(Employee()), Snapshot([heldSpot, free], waiting), Now);

        Assert.Equal(expected, decision.Outcome);
        if (expected == BookingRuleOutcome.Denied)
            Assert.Equal(BookingRejection.NoSpots, decision.Rejection);
        else
            Assert.Equal(free.Spot.Id, decision.SpotId);
    }

    /// <summary>
    /// Проверяет, что в личный лимит входят все действующие предварительные брони парковки, в том числе закреплённые
    /// на местах вне вместимости сотрудника: при N = 1 шестая чужая бронь даёт «Мест нет», хотя обычное место свободно.
    /// </summary>
    [Theory]
    [InlineData(5, BookingRuleOutcome.CreateHeld)]
    [InlineData(6, BookingRuleOutcome.Denied)]
    public void EveryWaitingBookingOfParkingCountsTowardsLimit(int heldElsewhere, BookingRuleOutcome expected)
    {
        var others = Enumerable.Range(1, heldElsewhere).Select(i => OtherHeld($"D{i}", SpotTag.Invalid)).ToList();
        var free = TestSpots.Free("A1");
        var spots = others.Select(other => other.Spot).Append(free).ToList();

        var decision = _rules.Create(Idle(Employee()), Snapshot(spots, others.Select(other => other.Waiting).ToList()), Now);

        Assert.Equal(expected, decision.Outcome);
        if (expected == BookingRuleOutcome.Denied)
            Assert.Equal(BookingRejection.NoSpots, decision.Rejection);
        else
            Assert.Equal(free.Spot.Id, decision.SpotId);
    }

    /// <summary>Проверяет, что после полуночи парковки снимок дня устарел и бронь на него создать нельзя.</summary>
    [Fact]
    public void CreateAtOrAfterMidnightIsRejectedAsStaleSnapshot()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _rules.Create(Idle(Employee()), Snapshot([TestSpots.Free()]), Midnight));
    }

    // ---------- Прибытие ----------

    /// <summary>Проверяет, что при прибытии назначается собственное скрытое закрепление брони.</summary>
    [Fact]
    public void ArriveAssignsOwnHeldSpot()
    {
        var user = Employee();
        var (booking, held) = Held(user, "A2");
        var free = TestSpots.WithLowerIdThan(held, () => TestSpots.Free("A1"));

        var decision = _rules.Arrive(user, booking, Snapshot([free, held], [new WaitingBooking(booking, user)]), FirstDue, Now);

        Assert.Equal(BookingRuleOutcome.Assign, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Equal(held.Spot.Id, decision.SpotId);
        Assert.Null(decision.EndReason);
        Assert.Null(decision.Rejection);
    }

    /// <summary>Проверяет, что виртуальная бронь при прибытии получает свободное незакреплённое место.</summary>
    [Fact]
    public void VirtualBookingArrivesToFreeSpot()
    {
        var user = Employee();
        var booking = Waiting(user);
        var free = TestSpots.Free();

        var decision = _rules.Arrive(user, booking, Snapshot([free], [new WaitingBooking(booking, user)]), FirstDue, Now);

        Assert.Equal(BookingRuleOutcome.Assign, decision.Outcome);
        Assert.Equal(free.Spot.Id, decision.SpotId);
    }

    /// <summary>Проверяет, что без подходящего места прибытие отменяет бронь с причиной «Мест нет».</summary>
    [Fact]
    public void ArriveWithoutCandidateCancelsWithNoSpots()
    {
        var user = Employee();
        var booking = Waiting(user);
        var (other, heldByOther) = OtherHeld();
        var waiting = new[] { new WaitingBooking(booking, user), other };

        var decision = _rules.Arrive(user, booking, Snapshot([heldByOther, TestSpots.Occupied("A2")], waiting), FirstDue, Now);

        Assert.Equal(BookingRuleOutcome.Cancel, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Equal(BookingEndReason.NoSpots, decision.EndReason);
        Assert.Null(decision.SpotId);
    }

    /// <summary>Проверяет, что повтор «Я приехал» возвращает сохранённое назначение, даже если свободны другие места.</summary>
    [Fact]
    public void RepeatedArriveReturnsSavedAssignment()
    {
        var user = Employee();
        var assignedSpot = TestSpots.OccupiedBy(user.Id, "A2");
        var booking = Assigned(user, assignedSpot.Spot.Id);
        var free = TestSpots.WithLowerIdThan(assignedSpot, () => TestSpots.Free("A1"));

        var decision = _rules.Arrive(user, booking, Snapshot([free, assignedSpot]), FirstDue, Now);

        Assert.Equal(BookingRuleOutcome.AlreadyAssigned, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Equal(assignedSpot.Spot.Id, decision.SpotId);
    }

    /// <summary>Проверяет, что повтор «Я приехал» после полуночи всё равно возвращает сохранённое назначение.</summary>
    [Fact]
    public void RepeatedArriveAfterMidnightStillReturnsSavedAssignment()
    {
        var user = Employee();
        var spotId = Guid.NewGuid();
        var booking = Assigned(user, spotId);

        var decision = _rules.Arrive(user, booking, Snapshot([]), FirstDue, Midnight.AddMinutes(5));

        Assert.Equal(BookingRuleOutcome.AlreadyAssigned, decision.Outcome);
        Assert.Equal(spotId, decision.SpotId);
    }

    /// <summary>
    /// Проверяет, что прибытие доступно в открытом окне ответа, даже если предложение продления ещё не сохранено; решение
    /// просит сохранить наступившее предложение (Р14).
    /// </summary>
    [Fact]
    public void ArriveInOpenReplyWindowBeforeOfferAssigns()
    {
        var user = Employee();
        var booking = Waiting(user);
        var free = TestSpots.Free();

        var decision = _rules.Arrive(user, booking, Snapshot([free], [new WaitingBooking(booking, user)]),
            FirstDue, FirstDue.AddMinutes(9));

        Assert.Equal(BookingRuleOutcome.Assign, decision.Outcome);
        Assert.Equal(free.Spot.Id, decision.SpotId);
        Assert.True(decision.SavesDueOffer);
    }

    /// <summary>Проверяет, что прибытие доступно, пока окно ответа на предложение продления открыто.</summary>
    [Fact]
    public void ArriveWhileExtensionOfferedAssigns()
    {
        var user = Employee();
        var booking = Offered(user);
        var free = TestSpots.Free();

        var decision = _rules.Arrive(user, booking, Snapshot([free], [new WaitingBooking(booking, user)]),
            WindowEnd, WindowEnd.AddMinutes(-1));

        Assert.Equal(BookingRuleOutcome.Assign, decision.Outcome);
        Assert.False(decision.SavesDueOffer);
    }

    /// <summary>
    /// Проверяет, что прибытие без места в открытом окне ответа, до сохранённого предложения, отменяет бронь «Мест нет» и
    /// просит сохранить наступившее предложение.
    /// </summary>
    [Fact]
    public void ArriveWithoutCandidateInWindowBeforeOfferSavesDueOffer()
    {
        var user = Employee();
        var booking = Waiting(user);
        var (other, heldByOther) = OtherHeld();

        var decision = _rules.Arrive(user, booking,
            Snapshot([heldByOther], [new WaitingBooking(booking, user), other]), FirstDue, FirstDue.AddMinutes(4));

        Assert.Equal(BookingRuleOutcome.Cancel, decision.Outcome);
        Assert.Equal(BookingEndReason.NoSpots, decision.EndReason);
        Assert.True(decision.SavesDueOffer);
    }

    /// <summary>Проверяет, что прибытие до срока первого часа не просит сохранять предложение: оно не наступило.</summary>
    [Fact]
    public void ArriveBeforeFirstDeadlineSavesNoOffer()
    {
        var user = Employee();
        var booking = Waiting(user);

        var decision = _rules.Arrive(user, booking,
            Snapshot([TestSpots.Free()], [new WaitingBooking(booking, user)]), FirstDue, Now);

        Assert.Equal(BookingRuleOutcome.Assign, decision.Outcome);
        Assert.False(decision.SavesDueOffer);
    }

    /// <summary>Проверяет, что прибытие после закрытия окна ответа сначала применяет переход по сроку: бронь истекает.</summary>
    [Fact]
    public void ArriveAfterReplyWindowClosedExpiresBooking()
    {
        var user = Employee();
        var booking = Waiting(user);

        var decision = _rules.Arrive(user, booking, Snapshot([TestSpots.Free()], [new WaitingBooking(booking, user)]),
            FirstDue, WindowEnd);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что прибытие в момент окончания окна ответа на предложение продления даёт истечение.</summary>
    [Fact]
    public void ArriveAtOfferedReplyWindowEndExpiresBooking()
    {
        var user = Employee();
        var booking = Offered(user);

        var decision = _rules.Arrive(user, booking, Snapshot([TestSpots.Free()], [new WaitingBooking(booking, user)]),
            WindowEnd, WindowEnd);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что в полночь парковки ожидающая бронь истекает и при прибытии.</summary>
    [Fact]
    public void ArriveAtMidnightExpiresBooking()
    {
        var user = Employee();
        var booking = Extended(user);

        var decision = _rules.Arrive(user, booking, Snapshot([TestSpots.Free()], [new WaitingBooking(booking, user)]),
            Midnight, Midnight);

        AssertExpired(booking, decision);
    }

    /// <summary>
    /// Проверяет, что повтор «Я приехал» для завершённой брони возвращает сохранённое назначение, как и для назначенной:
    /// повтор запроса для уже реализованной брони даёт тот же результат.
    /// </summary>
    [Fact]
    public void RepeatedArriveForCompletedBookingReturnsSavedAssignment()
    {
        var user = Employee();
        var spotId = Guid.NewGuid();
        var booking = Completed(user, spotId);

        var decision = _rules.Arrive(user, booking, Snapshot([TestSpots.Free()]), FirstDue, Now);

        Assert.Equal(BookingRuleOutcome.AlreadyAssigned, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Equal(spotId, decision.SpotId);
    }

    /// <summary>Проверяет, что прибытие по отменённой или истёкшей брони отклоняется: бронь не ожидает прибытия.</summary>
    [Theory]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Expired)]
    public void ArriveForCancelledOrExpiredBookingIsDenied(BookingStatus status)
    {
        var user = Employee();
        var booking = Ended(user, status);

        var decision = _rules.Arrive(user, booking, Snapshot([TestSpots.Free()]), FirstDue, Now);

        AssertDenied(BookingRejection.InvalidState, decision);
        Assert.Equal(booking.Id, decision.BookingId);
    }

    /// <summary>Проверяет, что прибытие принимает только владельца брони: другой пользователь — ошибка вызова.</summary>
    [Fact]
    public void ArriveRequiresBookingOwner()
    {
        var booking = Waiting(Employee());

        Assert.Throws<ArgumentException>(() =>
            _rules.Arrive(Employee(), booking, Snapshot([TestSpots.Free()]), FirstDue, Now));
    }

    // ---------- Продление ----------

    /// <summary>Проверяет, что в окне ответа бронь продлевается на час от момента ответа.</summary>
    [Fact]
    public void ExtendInReplyWindowGivesAnHourFromReply()
    {
        var booking = Offered(Employee());
        var reply = new DateTimeOffset(2026, 12, 7, 11, 2, 0, TimeSpan.Zero);

        var decision = _rules.Extend(booking, Snapshot([]), WindowEnd, reply);

        Assert.Equal(BookingRuleOutcome.Extend, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Equal(ExtendedDue, decision.NextCheckAt);
        Assert.Null(decision.Rejection);
        Assert.False(decision.SavesDueOffer);
    }

    /// <summary>Проверяет, что продление не выходит за полночь парковки.</summary>
    [Fact]
    public void ExtensionIsCappedAtMidnight()
    {
        var booking = Offered(Employee());
        var reply = new DateTimeOffset(2026, 12, 7, 23, 40, 0, TimeSpan.Zero);

        var decision = _rules.Extend(booking, Snapshot([]), Midnight, reply);

        Assert.Equal(BookingRuleOutcome.Extend, decision.Outcome);
        Assert.Equal(Midnight, decision.NextCheckAt);
    }

    /// <summary>Проверяет, что ответ в момент закрытия окна опоздал: сначала переход по сроку, и бронь истекает.</summary>
    [Fact]
    public void ExtendAtReplyWindowEndExpiresBooking()
    {
        var booking = Offered(Employee());

        var decision = _rules.Extend(booking, Snapshot([]), WindowEnd, WindowEnd);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что до наступления срока первого часа продлить нельзя: продление не предложено.</summary>
    [Fact]
    public void ExtendBeforeOfferIsDenied()
    {
        var booking = Waiting(Employee());

        var decision = _rules.Extend(booking, Snapshot([]), FirstDue, Now);

        AssertDenied(BookingRejection.ExtensionNotOffered, decision);
        Assert.Equal(booking.Id, decision.BookingId);
    }

    /// <summary>
    /// Проверяет, что наступившее предложение продления применяется перед командой (Р2): в открытом окне ответа бронь
    /// продлевается на час от ответа, даже если обработчик срока ещё не сохранил предложение; решение просит сохранить
    /// его вместе с продлением.
    /// </summary>
    [Fact]
    public void ExtendInWindowBeforeOfferIsGranted()
    {
        var booking = Waiting(Employee());
        var reply = new DateTimeOffset(2026, 12, 7, 11, 2, 0, TimeSpan.Zero);

        var decision = _rules.Extend(booking, Snapshot([]), FirstDue, reply);

        Assert.Equal(BookingRuleOutcome.Extend, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Equal(ExtendedDue, decision.NextCheckAt);
        Assert.True(decision.SavesDueOffer);
    }

    /// <summary>Проверяет, что продление ровно в срок первого часа, до предложения, уже проходит: граница правая открытая.</summary>
    [Fact]
    public void ExtendAtFirstDeadlineBeforeOfferIsGranted()
    {
        var booking = Waiting(Employee());

        var decision = _rules.Extend(booking, Snapshot([]), FirstDue, FirstDue);

        Assert.Equal(BookingRuleOutcome.Extend, decision.Outcome);
        Assert.Equal(FirstDue.AddHours(1), decision.NextCheckAt);
    }

    /// <summary>
    /// Проверяет, что окно ответа без сохранённого предложения отсчитывается от срока первого часа: продление в его
    /// конце даёт истечение.
    /// </summary>
    [Fact]
    public void ExtendAtWindowEndBeforeOfferExpiresBooking()
    {
        var booking = Waiting(Employee());

        var decision = _rules.Extend(booking, Snapshot([]), FirstDue, WindowEnd);

        AssertExpired(booking, decision);
    }

    /// <summary>
    /// Проверяет, что отмена в открытом окне ответа до сохранённого предложения — по-прежнему отмена по желанию
    /// сотрудника, но решение просит сначала сохранить наступившее предложение (Р14).
    /// </summary>
    [Fact]
    public void CancelInWindowBeforeOfferCancelsByUser()
    {
        var booking = Waiting(Employee());

        var decision = _rules.Cancel(booking, Snapshot([]), FirstDue, FirstDue.AddMinutes(5));

        Assert.Equal(BookingRuleOutcome.Cancel, decision.Outcome);
        Assert.Equal(BookingEndReason.UserRequested, decision.EndReason);
        Assert.True(decision.SavesDueOffer);
    }

    /// <summary>Проверяет, что продлить бронь можно только один раз.</summary>
    [Fact]
    public void SecondExtensionIsDenied()
    {
        var booking = Extended(Employee());

        var decision = _rules.Extend(booking, Snapshot([]), ExtendedDue, ExtendedDue.AddMinutes(-30));

        AssertDenied(BookingRejection.ExtensionAlreadyUsed, decision);
    }

    /// <summary>Проверяет, что продлить бронь, которая уже не ожидает прибытия, нельзя.</summary>
    [Theory]
    [InlineData(BookingStatus.Completed)]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Expired)]
    public void ExtendForEndedBookingIsDenied(BookingStatus status)
    {
        var booking = Ended(Employee(), status);

        var decision = _rules.Extend(booking, Snapshot([]), WindowEnd, Now);

        AssertDenied(BookingRejection.InvalidState, decision);
    }

    /// <summary>Проверяет, что назначенную бронь продлить нельзя.</summary>
    [Fact]
    public void ExtendForAssignedBookingIsDenied()
    {
        var booking = Assigned(Employee(), Guid.NewGuid());

        var decision = _rules.Extend(booking, Snapshot([]), WindowEnd, Now);

        AssertDenied(BookingRejection.InvalidState, decision);
    }

    // ---------- Отмена ----------

    /// <summary>Проверяет, что ожидающая бронь отменяется по желанию сотрудника.</summary>
    [Fact]
    public void CancelWaitingBookingIsUserRequested()
    {
        var (booking, _) = Held(Employee());

        var decision = _rules.Cancel(booking, Snapshot([]), FirstDue, Now);

        AssertCancelledByUser(booking, decision);
    }

    /// <summary>Проверяет, что в открытом окне ответа бронь отменяется, а не истекает.</summary>
    [Fact]
    public void CancelInOpenReplyWindowIsUserRequested()
    {
        var booking = Waiting(Employee());

        var decision = _rules.Cancel(booking, Snapshot([]), FirstDue, FirstDue.AddMinutes(5));

        AssertCancelledByUser(booking, decision);
    }

    /// <summary>Проверяет, что бронь с предложенным продлением отменяется, пока окно ответа открыто.</summary>
    [Fact]
    public void CancelWhileExtensionOfferedIsUserRequested()
    {
        var booking = Offered(Employee());

        var decision = _rules.Cancel(booking, Snapshot([]), WindowEnd, WindowEnd.AddMinutes(-1));

        AssertCancelledByUser(booking, decision);
    }

    /// <summary>Проверяет, что отмена после наступившего срока сначала применяет переход по сроку: бронь истекает.</summary>
    [Fact]
    public void CancelAfterReplyWindowClosedExpiresBooking()
    {
        var booking = Waiting(Employee());

        var decision = _rules.Cancel(booking, Snapshot([]), FirstDue, WindowEnd);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что отмена после окончания окна ответа на предложение продления даёт истечение.</summary>
    [Fact]
    public void CancelAfterOfferedWindowEndExpiresBooking()
    {
        var booking = Offered(Employee());

        var decision = _rules.Cancel(booking, Snapshot([]), WindowEnd, WindowEnd.AddMinutes(1));

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что отмена после окончания срока продления даёт истечение.</summary>
    [Fact]
    public void CancelAfterExtensionDeadlineExpiresBooking()
    {
        var booking = Extended(Employee());

        var decision = _rules.Cancel(booking, Snapshot([]), ExtendedDue, ExtendedDue);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что в полночь парковки отмена даёт истечение.</summary>
    [Fact]
    public void CancelAtMidnightExpiresBooking()
    {
        var booking = Waiting(Employee());

        var decision = _rules.Cancel(booking, Snapshot([]), Midnight, Midnight);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что повтор отмены для брони, которая уже не ожидает прибытия, ничего не меняет.</summary>
    [Theory]
    [InlineData(BookingStatus.Completed)]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Expired)]
    public void CancelForEndedBookingChangesNothing(BookingStatus status)
    {
        var booking = Ended(Employee(), status);

        var decision = _rules.Cancel(booking, Snapshot([]), FirstDue, Now);

        AssertNoChange(booking, decision);
    }

    /// <summary>Проверяет, что назначенную бронь отменить нельзя: отмена ничего не меняет.</summary>
    [Fact]
    public void CancelForAssignedBookingChangesNothing()
    {
        var booking = Assigned(Employee(), Guid.NewGuid());

        var decision = _rules.Cancel(booking, Snapshot([]), FirstDue, Now);

        AssertNoChange(booking, decision);
    }

    /// <summary>
    /// Проверяет, что бронь, которую отменяет ручное «Занял» на любом месте, отменяется по желанию сотрудника
    /// (решение пользователя 2026-12-07).
    /// </summary>
    [Fact]
    public void BookingCancelledByManualOccupyIsUserRequested()
    {
        var user = Employee();
        var (booking, _) = Held(user);
        var other = TestSpots.Free("B1");
        var occupy = BusinessLogicServices.Get<IManualSpotRules>()
            .EvaluateOccupy(new ActorState(user, booking.Id, null), other);
        Assert.Equal(booking.Id, occupy.CancelledBookingId);

        var decision = _rules.Cancel(booking, Snapshot([]), FirstDue, Now);

        AssertCancelledByUser(booking, decision);
    }

    /// <summary>
    /// Проверяет, что при отмене брони ручным «Занял» после наступившего срока сначала применяется переход по сроку:
    /// бронь истекает, а не отменяется.
    /// </summary>
    [Fact]
    public void BookingCancelledByManualOccupyAfterDeadlineExpires()
    {
        var user = Employee();
        var booking = Offered(user);
        var occupy = BusinessLogicServices.Get<IManualSpotRules>()
            .EvaluateOccupy(new ActorState(user, booking.Id, null), TestSpots.Free("B1"));
        Assert.Equal(booking.Id, occupy.CancelledBookingId);

        var decision = _rules.Cancel(booking, Snapshot([]), WindowEnd, WindowEnd);

        AssertExpired(booking, decision);
    }

    // ---------- Срок ----------

    /// <summary>Проверяет, что в срок первого часа брони предлагается продление с окном ответа 10 минут.</summary>
    [Fact]
    public void FirstDeadlineOffersExtensionWithTenMinuteWindow()
    {
        var booking = Waiting(Employee());

        var decision = _rules.OnDeadline(booking, Snapshot([]), FirstDue, FirstDue);

        Assert.Equal(BookingRuleOutcome.OfferExtension, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Equal(WindowEnd, decision.NextCheckAt);
    }

    /// <summary>Проверяет, что срок, обработанный с опозданием в открытом окне, всё ещё предлагает продление до прежнего конца окна.</summary>
    [Fact]
    public void LateDeadlineInsideWindowOffersExtensionUntilWindowEnd()
    {
        var booking = Waiting(Employee());

        var decision = _rules.OnDeadline(booking, Snapshot([]), FirstDue, FirstDue.AddMinutes(4));

        Assert.Equal(BookingRuleOutcome.OfferExtension, decision.Outcome);
        Assert.Equal(WindowEnd, decision.NextCheckAt);
    }

    /// <summary>Проверяет, что окно ответа не выходит за полночь парковки.</summary>
    [Fact]
    public void ReplyWindowIsCappedAtMidnight()
    {
        var booking = Waiting(Employee());
        var lateDue = new DateTimeOffset(2026, 12, 7, 23, 55, 0, TimeSpan.Zero);

        var decision = _rules.OnDeadline(booking, Snapshot([]), lateDue, lateDue);

        Assert.Equal(BookingRuleOutcome.OfferExtension, decision.Outcome);
        Assert.Equal(Midnight, decision.NextCheckAt);
    }

    /// <summary>Проверяет, что срок первого часа, ограниченный полуночью, сразу даёт истечение без предложения продления.</summary>
    [Fact]
    public void FirstDeadlineAtMidnightExpiresBooking()
    {
        var booking = Waiting(Employee());

        var decision = _rules.OnDeadline(booking, Snapshot([]), Midnight, Midnight);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что срок, обработанный с опозданием до конца окна ответа, сразу даёт истечение.</summary>
    [Fact]
    public void DeadlineHandledAtWindowEndExpiresBooking()
    {
        var booking = Waiting(Employee());

        var decision = _rules.OnDeadline(booking, Snapshot([]), FirstDue, WindowEnd);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что без ответа на предложение продления бронь истекает в конце окна.</summary>
    [Fact]
    public void UnansweredOfferExpiresAtWindowEnd()
    {
        var booking = Offered(Employee());

        var decision = _rules.OnDeadline(booking, Snapshot([]), WindowEnd, WindowEnd);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что по сроку продления бронь истекает без второго предложения.</summary>
    [Fact]
    public void ExtendedBookingExpiresAtExtensionDeadline()
    {
        var booking = Extended(Employee());

        var decision = _rules.OnDeadline(booking, Snapshot([]), ExtendedDue, ExtendedDue);

        AssertExpired(booking, decision);
    }

    /// <summary>Проверяет, что устаревший срок (актуальный срок стадии ещё не наступил) ничего не меняет.</summary>
    [Fact]
    public void StaleDeadlineBeforeCurrentOneChangesNothing()
    {
        var booking = Extended(Employee());

        var decision = _rules.OnDeadline(booking, Snapshot([]), ExtendedDue, WindowEnd);

        AssertNoChange(booking, decision);
    }

    /// <summary>Проверяет, что обработка срока до наступления срока первого часа ничего не меняет.</summary>
    [Fact]
    public void DeadlineBeforeFirstHourChangesNothing()
    {
        var booking = Waiting(Employee());

        var decision = _rules.OnDeadline(booking, Snapshot([]), FirstDue, FirstDue.AddTicks(-1));

        AssertNoChange(booking, decision);
    }

    /// <summary>Проверяет, что срок брони, которая уже не ожидает прибытия, устарел и ничего не меняет.</summary>
    [Theory]
    [InlineData(BookingStatus.Completed)]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.Expired)]
    public void DeadlineForEndedBookingChangesNothing(BookingStatus status)
    {
        var booking = Ended(Employee(), status);

        var decision = _rules.OnDeadline(booking, Snapshot([]), FirstDue, WindowEnd);

        AssertNoChange(booking, decision);
    }

    /// <summary>Проверяет, что срок назначенной брони устарел и ничего не меняет.</summary>
    [Fact]
    public void DeadlineForAssignedBookingChangesNothing()
    {
        var booking = Assigned(Employee(), Guid.NewGuid());

        var decision = _rules.OnDeadline(booking, Snapshot([]), FirstDue, Midnight);

        AssertNoChange(booking, decision);
    }

    // ---------- Общее ----------

    /// <summary>Проверяет, что бронь другой парковки, чем снимок, — ошибка вызова.</summary>
    [Fact]
    public void BookingFromAnotherParkingIsRejected()
    {
        var user = Employee();
        var foreign = new Booking(user.Id, Guid.NewGuid(), TestBookings.CreatedAt);

        Assert.Throws<ArgumentException>(() => _rules.OnDeadline(foreign, Snapshot([]), FirstDue, FirstDue));
        Assert.Throws<ArgumentException>(() => _rules.Cancel(foreign, Snapshot([]), FirstDue, Now));
        Assert.Throws<ArgumentException>(() => _rules.Extend(foreign, Snapshot([]), FirstDue, Now));
        Assert.Throws<ArgumentException>(() => _rules.Arrive(user, foreign, Snapshot([]), FirstDue, Now));
    }

    private static void AssertDenied(BookingRejection expected, BookingDecision decision)
    {
        Assert.Equal(BookingRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(expected, decision.Rejection);
        Assert.Null(decision.SpotId);
        Assert.Null(decision.NextCheckAt);
        Assert.Null(decision.EndReason);
    }

    private static void AssertExpired(Booking booking, BookingDecision decision)
    {
        Assert.Equal(BookingRuleOutcome.Expire, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Null(decision.SpotId);
        Assert.Null(decision.NextCheckAt);
        Assert.Null(decision.Rejection);
        Assert.Null(decision.EndReason);
    }

    private static void AssertCancelledByUser(Booking booking, BookingDecision decision)
    {
        Assert.Equal(BookingRuleOutcome.Cancel, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Equal(BookingEndReason.UserRequested, decision.EndReason);
        Assert.Null(decision.Rejection);
    }

    private static void AssertNoChange(Booking booking, BookingDecision decision)
    {
        Assert.Equal(BookingRuleOutcome.NoChange, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Null(decision.Rejection);
        Assert.Null(decision.NextCheckAt);
    }
}
