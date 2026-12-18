using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Tests.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;
using static ParkMark.BusinessLogic.Tests.Bookings.TestBookings;

namespace ParkMark.BusinessLogic.Tests.Bookings;

/// <summary>
/// Напоминание о брони через контракт <see cref="IBookingRules"/>: когда его планировать (создание и продление) и
/// напоминать ли, когда пришло его время.
/// </summary>
public sealed class BookingReminderRulesTests
{
    private readonly IBookingRules _rules = BusinessLogicServices.Get<IBookingRules>();

    /// <summary>Срок первого часа для брони, созданной в <see cref="TestBookings.Now"/>.</summary>
    private static readonly DateTimeOffset FirstDue = new(2026, 12, 7, 11, 0, 0, TimeSpan.Zero);

    /// <summary>Срок продления при ответе в 11:02.</summary>
    private static readonly DateTimeOffset ExtendedDue = new(2026, 12, 7, 12, 2, 0, TimeSpan.Zero);

    private static ActorState Idle(User user) => new(user, null, null);

    // ---------- Когда планировать ----------

    /// <summary>Проверяет, что новая бронь планирует напоминание за 15 минут до срока первого часа.</summary>
    [Fact]
    public void CreatePlansReminderQuarterHourBeforeFirstDeadline()
    {
        var held = _rules.Create(Idle(Employee()), Snapshot([TestSpots.Free()]), Now);
        var (other, heldSpot) = OtherHeld();
        var queued = _rules.Create(Idle(Employee()), Snapshot([heldSpot], [other]), Now);

        Assert.Equal(FirstDue.AddMinutes(-15), held.ReminderAt);
        Assert.Equal(BookingRuleOutcome.CreateVirtual, queued.Outcome);
        Assert.Equal(FirstDue.AddMinutes(-15), queued.ReminderAt);
    }

    /// <summary>
    /// Проверяет, что бронь, созданная у полуночи, когда до срока 15 минут или меньше, напоминания не планирует, а
    /// созданная на минуту раньше — планирует.
    /// </summary>
    [Theory]
    [InlineData(45, null)]
    [InlineData(50, null)]
    [InlineData(44, 45)]
    public void CreateNearMidnightPlansReminderOnlyIfMoreThanQuarterHourLeft(int createdAtMinute, int? reminderMinute)
    {
        var createdAt = new DateTimeOffset(2026, 12, 7, 23, createdAtMinute, 0, TimeSpan.Zero);

        var decision = _rules.Create(Idle(Employee()), Snapshot([TestSpots.Free()]), createdAt);

        Assert.Equal(Midnight, decision.NextCheckAt);
        Assert.Equal(
            reminderMinute is { } minute ? new DateTimeOffset(2026, 12, 7, 23, minute, 0, TimeSpan.Zero) : null,
            decision.ReminderAt);
    }

    /// <summary>Проверяет, что продление планирует напоминание за 15 минут до срока продления.</summary>
    [Fact]
    public void ExtendPlansReminderBeforeExtendedDeadline()
    {
        var reply = new DateTimeOffset(2026, 12, 7, 11, 2, 0, TimeSpan.Zero);

        var decision = _rules.Extend(Offered(Employee()), Snapshot([]), FirstDue.AddMinutes(10), reply);

        Assert.Equal(BookingRuleOutcome.Extend, decision.Outcome);
        Assert.Equal(ExtendedDue.AddMinutes(-15), decision.ReminderAt);
    }

    /// <summary>Проверяет, что продление у полуночи (до срока меньше 15 минут) напоминания не планирует.</summary>
    [Fact]
    public void ExtendNearMidnightPlansNoReminder()
    {
        var reply = new DateTimeOffset(2026, 12, 7, 23, 50, 0, TimeSpan.Zero);

        var decision = _rules.Extend(Offered(Employee()), Snapshot([]), Midnight, reply);

        Assert.Equal(BookingRuleOutcome.Extend, decision.Outcome);
        Assert.Null(decision.ReminderAt);
    }

    /// <summary>Проверяет, что решения, не начинающие ожидание, напоминания не планируют.</summary>
    [Fact]
    public void OtherDecisionsPlanNoReminder()
    {
        var booking = Waiting(Employee());

        Assert.Null(_rules.OnDeadline(booking, Snapshot([]), FirstDue, FirstDue).ReminderAt);
        Assert.Null(_rules.Cancel(booking, Snapshot([]), FirstDue, Now).ReminderAt);
    }

    // ---------- Напоминать ли ----------

    /// <summary>
    /// Проверяет, что ждущей брони за 15 минут до срока первого часа напоминают о сроке, после которого можно будет
    /// продлить бронь; бронь при этом не меняется.
    /// </summary>
    [Fact]
    public void WaitingBookingIsRemindedThatExtensionWillBeOffered()
    {
        var booking = Waiting(Employee());

        var decision = _rules.OnReminder(booking, Snapshot([]), FirstDue, FirstDue.AddMinutes(-15));

        Assert.Equal(BookingRuleOutcome.Remind, decision.Outcome);
        Assert.Equal(booking.Id, decision.BookingId);
        Assert.Equal(FirstDue, decision.NextCheckAt);
        Assert.True(decision.ExtensionOfferFollows);
        Assert.Equal(BookingStatus.Active, booking.Status);
    }

    /// <summary>Проверяет, что продлённой брони напоминают о сроке, после которого она истечёт.</summary>
    [Fact]
    public void ExtendedBookingIsRemindedThatItWillExpire()
    {
        var booking = Extended(Employee());

        var decision = _rules.OnReminder(booking, Snapshot([]), ExtendedDue, ExtendedDue.AddMinutes(-15));

        Assert.Equal(BookingRuleOutcome.Remind, decision.Outcome);
        Assert.Equal(ExtendedDue, decision.NextCheckAt);
        Assert.False(decision.ExtensionOfferFollows);
    }

    /// <summary>
    /// Проверяет, что напоминание о сроке первого часа, пришедшее после продления (срок сменился), ничего не даёт:
    /// правило смотрит на текущий срок стадии, а до него ещё больше 15 минут.
    /// </summary>
    [Fact]
    public void ReminderForChangedDeadlineIsNotSent()
    {
        var booking = Extended(Employee());

        var decision = _rules.OnReminder(booking, Snapshot([]), ExtendedDue, FirstDue.AddMinutes(3));

        Assert.Equal(BookingRuleOutcome.NoChange, decision.Outcome);
    }

    /// <summary>
    /// Проверяет, что брони со сроком первого часа в полночь напоминают об истечении: в полночь продления нет.
    /// </summary>
    [Fact]
    public void BookingDueAtMidnightIsRemindedThatItWillExpire()
    {
        var booking = Waiting(Employee(), createdAt: new DateTimeOffset(2026, 12, 7, 23, 30, 0, TimeSpan.Zero));

        var decision = _rules.OnReminder(booking, Snapshot([]), Midnight, Midnight.AddMinutes(-15));

        Assert.Equal(BookingRuleOutcome.Remind, decision.Outcome);
        Assert.False(decision.ExtensionOfferFollows);
    }

    /// <summary>
    /// Проверяет, что напоминания нет, если бронь уже не ждёт: продление предложено, сотрудник приехал или бронь
    /// окончилась.
    /// </summary>
    [Fact]
    public void BookingThatNoLongerWaitsIsNotReminded()
    {
        var owner = Employee();
        Booking[] bookings =
        [
            Offered(owner),
            Assigned(owner, Guid.NewGuid()),
            Ended(owner, BookingStatus.Cancelled),
            Ended(owner, BookingStatus.Expired)
        ];

        Assert.All(bookings, booking => Assert.Equal(
            BookingRuleOutcome.NoChange,
            _rules.OnReminder(booking, Snapshot([]), FirstDue, FirstDue.AddMinutes(-15)).Outcome));
    }

    /// <summary>
    /// Проверяет, что опоздавшее напоминание (срок уже наступил) и напоминание раньше своего времени ничего не дают.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-16)]
    public void ReminderOutsideItsQuarterHourIsNotSent(int minutesFromDue)
    {
        var booking = Waiting(Employee());

        var decision = _rules.OnReminder(booking, Snapshot([]), FirstDue, FirstDue.AddMinutes(minutesFromDue));

        Assert.Equal(BookingRuleOutcome.NoChange, decision.Outcome);
    }
}
