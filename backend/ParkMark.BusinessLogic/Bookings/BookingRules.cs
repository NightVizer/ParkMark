using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Bookings;

/// <summary>
/// Реализует <see cref="IBookingRules"/>: N считает <see cref="ICapacityRules"/>, место выбирает
/// <see cref="ISpotSelectionRules"/>, условия приёма — <see cref="BookingLimitRules"/>, сроки и переход по сроку перед
/// командой — <see cref="BookingLifetimeRules"/>.
/// </summary>
internal sealed class BookingRules(
    ICapacityRules capacity,
    ISpotSelectionRules spots,
    BookingLimitRules limits,
    BookingLifetimeRules lifetime) : IBookingRules
{
    /// <inheritdoc />
    public BookingDecision Create(ActorState actor, BookingSnapshot state, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(state);
        if (now >= state.MidnightUtc)
            throw new ArgumentOutOfRangeException(nameof(now), "Снимок относится к уже окончившемуся дню парковки.");

        var user = actor.User;
        var personalCapacity = capacity.CountCapacity(user, state.Spots);
        var virtualCount = state.Waiting.Count(waiting => waiting.Booking.HeldSpotId is null);
        var selection = spots.PickSpot(user, state.Spots, ownBookingId: null);
        var hasCandidate = selection.Outcome == SpotSelectionOutcome.Selected;

        if (limits.Check(actor, personalCapacity, state.Waiting.Count, virtualCount, hasCandidate) is { } rejection)
            return BookingDecision.Denied(null, rejection);

        var firstDeadline = lifetime.FirstDeadline(now, state.MidnightUtc);
        var reminderAt = lifetime.ReminderAt(now, firstDeadline);
        return hasCandidate
            ? BookingDecision.CreateHeld(selection.SpotId!.Value, firstDeadline, reminderAt)
            : BookingDecision.CreateVirtual(firstDeadline, reminderAt);
    }

    /// <inheritdoc />
    public BookingDecision Arrive(User user, Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureSameParking(booking, state);
        if (booking.UserId != user.Id)
            throw new ArgumentException("Прибыть по брони может только её владелец.", nameof(user));

        if (booking is { Status: BookingStatus.Assigned or BookingStatus.Completed, AssignedSpotId: { } assignedSpotId })
            return BookingDecision.AlreadyAssigned(booking.Id, assignedSpotId);
        if (!booking.IsPendingArrival)
            return BookingDecision.Denied(booking.Id, BookingRejection.InvalidState);
        var due = DueFirst(booking, state, dueAt, now);
        if (due.Expired is { } expired)
            return expired;

        var selection = spots.PickSpot(user, state.Spots, booking.Id);
        var decision = selection.Outcome == SpotSelectionOutcome.Selected
            ? BookingDecision.Assign(booking.Id, selection.SpotId!.Value)
            : BookingDecision.Cancel(booking.Id, BookingEndReason.NoSpots);
        return due.OfferDue ? decision.SavingDueOffer() : decision;
    }

    /// <inheritdoc />
    public BookingDecision Extend(Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now)
    {
        EnsureSameParking(booking, state);

        if (!booking.IsPendingArrival)
            return BookingDecision.Denied(booking.Id, BookingRejection.InvalidState);
        var due = DueFirst(booking, state, dueAt, now);
        if (due.Expired is { } expired)
            return expired;
        // Наступившее предложение продления применяется перед командой так же, как истечение (Р2): окно ответа уже
        // открыто от срока первого часа, даже если обработчик срока предложение ещё не сохранил.
        if (due.OfferDue)
            return Extended(booking, state, now).SavingDueOffer();
        if (booking.Status == BookingStatus.ExtensionOffered)
            return Extended(booking, state, now);

        return BookingDecision.Denied(booking.Id,
            booking.WasExtended ? BookingRejection.ExtensionAlreadyUsed : BookingRejection.ExtensionNotOffered);
    }

    /// <inheritdoc />
    public BookingDecision Cancel(Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now,
        BookingEndReason reason = BookingEndReason.UserRequested)
    {
        EnsureSameParking(booking, state);

        if (!booking.IsPendingArrival)
            return BookingDecision.NoChange(booking.Id);

        var due = DueFirst(booking, state, dueAt, now);
        if (due.Expired is { } expired)
            return expired;

        var cancel = BookingDecision.Cancel(booking.Id, reason);
        return due.OfferDue ? cancel.SavingDueOffer() : cancel;
    }

    /// <inheritdoc />
    public BookingDecision OnDeadline(Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now)
    {
        EnsureSameParking(booking, state);

        if (!booking.IsPendingArrival)
            return BookingDecision.NoChange(booking.Id);

        return lifetime.DueTransition(booking, dueAt, state.MidnightUtc, now) ?? BookingDecision.NoChange(booking.Id);
    }

    /// <inheritdoc />
    public BookingDecision OnReminder(Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now)
    {
        EnsureSameParking(booking, state);

        // Ждёт только бронь без предложения продления: предложенной о сроке уже сообщило само предложение.
        if (booking.Status != BookingStatus.Active || !lifetime.IsReminderDue(dueAt, now))
            return BookingDecision.NoChange(booking.Id);

        var extensionOfferFollows = !booking.WasExtended && dueAt < state.MidnightUtc;
        return BookingDecision.Remind(booking.Id, dueAt, extensionOfferFollows);
    }

    /// <summary>Продление от момента ответа <paramref name="now"/> с напоминанием о сроке продления.</summary>
    private BookingDecision Extended(Booking booking, BookingSnapshot state, DateTimeOffset now)
    {
        var deadline = lifetime.ExtendedDeadline(now, state.MidnightUtc);
        return BookingDecision.Extend(booking.Id, deadline, lifetime.ReminderAt(now, deadline));
    }

    /// <summary>
    /// Переход по сроку перед командой («сначала наступивший срок»): истечение, если бронь к этому моменту истекла, —
    /// тогда решение команды и есть истечение; иначе — наступило ли предложение продления, которое ещё не сохранено.
    /// Такое предложение считается сделанным: команда выполняется, а решение просит его сохранить.
    /// </summary>
    private (BookingDecision? Expired, bool OfferDue) DueFirst(
        Booking booking, BookingSnapshot state, DateTimeOffset dueAt, DateTimeOffset now) =>
        lifetime.DueTransition(booking, dueAt, state.MidnightUtc, now) switch
        {
            { Outcome: BookingRuleOutcome.Expire } expired => (expired, false),
            { Outcome: BookingRuleOutcome.OfferExtension } => (null, true),
            _ => (null, false)
        };

    private static void EnsureSameParking(Booking booking, BookingSnapshot state)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(state);
        if (booking.ParkingId != state.ParkingId)
            throw new ArgumentException("Бронь должна относиться к парковке снимка.", nameof(booking));
    }
}
