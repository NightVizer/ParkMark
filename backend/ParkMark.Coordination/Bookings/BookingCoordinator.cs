using Microsoft.Extensions.Options;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.Coordination.History;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Bookings;

/// <summary>
/// Реализует <see cref="IBookingCoordinator"/>. Команда по брони — одна транзакция под блокировкой парковки на снимке;
/// срок стадии — срок ожидающего задания. Отказ, исход которого правила требуют записать (отказ без брони, истечение
/// перед командой), фиксируется. Срок стадии, задание срока, отмену и истечение ведёт <see cref="BookingLifecycle"/>;
/// продление и предложение продления координатор применяет сам.
/// </summary>
internal sealed class BookingCoordinator(
    ScenarioRunner runner,
    ParkingSnapshotReader snapshots,
    IUserRepository users,
    IBookingRepository bookings,
    IParkingRepository parkings,
    ISchedulerRepository scheduler,
    IBookingRules rules,
    BookingLifecycle lifecycle,
    BookingViews views,
    ISpotChangeCoordinator spotChanges,
    IHistoryRecorder history,
    INotificationOutbox notifications,
    ILogContextScopeFactory logScopes,
    IOptions<CoordinationOptions> options,
    TimeProvider time,
    IAppLogger<BookingCoordinator> log) : IBookingCoordinator
{
    /// <inheritdoc />
    public Task<ScenarioResult<BookingView>> CreateAsync(Guid userId, CancellationToken ct) =>
        runner.RunAsync<BookingView>("bookings.create", async (scope, token) =>
        {
            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return ScenarioResult<BookingView>.Fail(CoordinationErrorCodes.Unauthenticated);

            var snapshot = await snapshots.ReadForChangeAsync(token);
            var parking = snapshot.Parking;
            var decision = rules.Create(snapshot.Actor(user), snapshot.BookingState(scope.Now), scope.Now);
            if (decision.Outcome == BookingRuleOutcome.Denied)
            {
                var error = ToError(decision.Rejection!.Value, parking);
                await history.RecordBookingAsync(scope, parking.Id, new BookingHistoryEvent(
                    HistoryActionType.BookingCreated,
                    HistoryStatus.Rejected,
                    EventKeys.RefusalWithoutBooking(user.Id, scope.Now),
                    user.Id,
                    BookingId: null,
                    PreviousStatus: null,
                    NewStatus: null,
                    error.Code), token);
                scope.KeepOnDenial();
                return ScenarioResult<BookingView>.Fail(error);
            }

            var booking = new Booking(user.Id, parking.Id, scope.Now);
            if (decision.Outcome == BookingRuleOutcome.CreateHeld)
                booking.HoldSpot(decision.SpotId!.Value);
            else if (decision.Outcome != BookingRuleOutcome.CreateVirtual)
                throw new InvalidOperationException($"Решение {decision.Outcome} не создаёт бронь.");

            await bookings.AddAsync(booking, token);
            snapshot.Track(booking, user);
            var deadline = decision.NextCheckAt!.Value;
            await lifecycle.ScheduleDeadlineAsync(booking.Id, deadline, token);
            await history.RecordBookingAsync(scope, parking.Id, new BookingHistoryEvent(
                HistoryActionType.BookingCreated,
                HistoryStatus.Succeeded,
                EventKeys.Booking(booking.Id, decision.Outcome, scope.Now),
                user.Id,
                booking.Id,
                PreviousStatus: null,
                booking.Status), token);
            return ScenarioResult<BookingView>.Ok(BookingViews.ToView(booking, deadline, parking));
        }, ct);

    /// <inheritdoc />
    public async Task<BookingView?> GetCurrentAsync(Guid userId, CancellationToken ct)
    {
        var booking = await bookings.GetCurrentByUserIdAsync(userId, ct);
        if (booking is null)
            return null;

        var parking = await parkings.GetByIdAsync(booking.ParkingId, ct)
            ?? throw new InvalidOperationException($"Парковки брони {booking.Id} нет в БД.");
        return await views.ReadAsync(booking, parking, ct);
    }

    /// <inheritdoc />
    public Task<ScenarioResult<BookingView>> ExtendAsync(Guid userId, Guid bookingId, CancellationToken ct) =>
        runner.RunAsync<BookingView>("bookings.extend", async (scope, token) =>
        {
            var snapshot = await snapshots.ReadForChangeAsync(token);
            var booking = await FindOwnBookingAsync(snapshot, userId, bookingId, token);
            if (booking is null)
                return ScenarioResult<BookingView>.Fail(CoordinationErrorCodes.BookingNotFound);

            var deadline = await lifecycle.GetStageDeadlineAsync(booking, scope.Now, token);
            var decision = rules.Extend(booking, snapshot.BookingState(booking.CreatedAt), deadline.DueAt, scope.Now);
            switch (decision.Outcome)
            {
                case BookingRuleOutcome.Extend:
                    var previous = booking.Status;
                    booking.Extend();
                    var trigger = deadline.Trigger!;
                    trigger.Cancel();
                    var extendedUntil = decision.NextCheckAt!.Value;
                    await lifecycle.ReplaceDeadlineAsync(trigger, extendedUntil, token);
                    await history.RecordBookingAsync(scope, snapshot.Parking.Id, new BookingHistoryEvent(
                        HistoryActionType.BookingExtended,
                        HistoryStatus.Succeeded,
                        EventKeys.Booking(booking.Id, decision.Outcome, deadline.DueAt),
                        userId,
                        booking.Id,
                        previous,
                        booking.Status), token);
                    return ScenarioResult<BookingView>.Ok(BookingViews.ToView(booking, extendedUntil, snapshot.Parking));
                case BookingRuleOutcome.Expire:
                    await EndAsync(scope, snapshot, booking, deadline, decision, initiatorId: null, token);
                    scope.KeepOnDenial();
                    return ScenarioResult<BookingView>.Fail(CoordinationErrorCodes.BookingNotActive);
                case BookingRuleOutcome.Denied:
                    return ScenarioResult<BookingView>.Fail(ToError(decision.Rejection!.Value, snapshot.Parking));
                default:
                    throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у продления.");
            }
        }, ct);

    /// <inheritdoc />
    public Task<ScenarioResult<ArrivalView>> ArriveAsync(Guid userId, Guid bookingId, CancellationToken ct) =>
        runner.RunAsync<ArrivalView>("bookings.arrive", async (scope, token) =>
        {
            var snapshot = await snapshots.ReadForChangeAsync(token);
            var booking = await FindOwnBookingAsync(snapshot, userId, bookingId, token);
            if (booking is null)
                return ScenarioResult<ArrivalView>.Fail(CoordinationErrorCodes.BookingNotFound);

            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return ScenarioResult<ArrivalView>.Fail(CoordinationErrorCodes.Unauthenticated);

            var deadline = await lifecycle.GetStageDeadlineAsync(booking, scope.Now, token);
            var decision = rules.Arrive(user, booking, snapshot.BookingState(booking.CreatedAt), deadline.DueAt, scope.Now);
            switch (decision.Outcome)
            {
                case BookingRuleOutcome.Assign:
                    return ScenarioResult<ArrivalView>.Ok(
                        await AssignAsync(scope, snapshot, user, booking, deadline, decision, token));
                case BookingRuleOutcome.AlreadyAssigned:
                    // Повтор «Я приехал»: то же назначение без записи и уведомления.
                    return ScenarioResult<ArrivalView>.Ok(ToArrival(snapshot, booking, decision.SpotId!.Value));
                case BookingRuleOutcome.Cancel:
                    // Места нет: отмена «Мест нет» с уведомлением сохраняется вместе с отказом.
                    await EndAsync(scope, snapshot, booking, deadline, decision, userId, token);
                    scope.KeepOnDenial();
                    return ScenarioResult<ArrivalView>.Fail(
                        new ScenarioError(CoordinationErrorCodes.NoSpots, snapshot.Parking.AlternativeAddress));
                case BookingRuleOutcome.Expire:
                    await EndAsync(scope, snapshot, booking, deadline, decision, initiatorId: null, token);
                    scope.KeepOnDenial();
                    return ScenarioResult<ArrivalView>.Fail(CoordinationErrorCodes.BookingNotActive);
                case BookingRuleOutcome.Denied:
                    return ScenarioResult<ArrivalView>.Fail(ToError(decision.Rejection!.Value, snapshot.Parking));
                default:
                    throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у прибытия.");
            }
        }, ct);

    /// <summary>
    /// Прибытие с местом: бронь назначается, прежнее задание срока снимается, в историю пишется BookingAssigned, затем
    /// место занимается со всеми последствиями для других броней.
    /// </summary>
    private async Task<ArrivalView> AssignAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User user,
        Booking booking,
        StageDeadline deadline,
        BookingDecision decision,
        CancellationToken ct)
    {
        var previous = booking.Status;
        var previousHeldSpotId = booking.HeldSpotId;
        var spotId = decision.SpotId!.Value;
        booking.AssignOnArrival(spotId, scope.Now);
        deadline.Trigger!.Cancel();
        await history.RecordBookingAsync(scope, snapshot.Parking.Id, new BookingHistoryEvent(
            HistoryActionType.BookingAssigned,
            HistoryStatus.Succeeded,
            EventKeys.Booking(booking.Id, decision.Outcome, deadline.DueAt),
            user.Id,
            booking.Id,
            previous,
            booking.Status), ct);
        await spotChanges.ApplyArrivalAsync(scope, snapshot, user, booking, previousHeldSpotId, ct);
        return ToArrival(snapshot, booking, spotId);
    }

    /// <summary>Назначение брони: место с этажом и текущим статусом и время назначения.</summary>
    private static ArrivalView ToArrival(ParkingSnapshot snapshot, Booking booking, Guid spotId)
    {
        var spot = snapshot.FindSpot(spotId)
            ?? throw new InvalidOperationException($"Места {spotId} брони {booking.Id} нет в снимке парковки.");
        var assignedAt = booking.AssignedAt
            ?? throw new InvalidOperationException($"У назначенной брони {booking.Id} нет времени назначения.");
        return new ArrivalView(booking.Id, snapshot.RefOf(spot), assignedAt);
    }

    /// <inheritdoc />
    public Task<ScenarioResult> CancelAsync(Guid userId, Guid bookingId, CancellationToken ct) =>
        runner.RunAsync("bookings.cancel", async (scope, token) =>
        {
            var snapshot = await snapshots.ReadForChangeAsync(token);
            var booking = await FindOwnBookingAsync(snapshot, userId, bookingId, token);
            if (booking is null)
                return ScenarioResult.Fail(CoordinationErrorCodes.BookingNotFound);

            var deadline = await lifecycle.GetStageDeadlineAsync(booking, scope.Now, token);
            var decision = rules.Cancel(booking, snapshot.BookingState(booking.CreatedAt), deadline.DueAt, scope.Now);
            switch (decision.Outcome)
            {
                case BookingRuleOutcome.Cancel:
                    await EndAsync(scope, snapshot, booking, deadline, decision, userId, token);
                    break;
                case BookingRuleOutcome.Expire:
                    // Бронь истекла к моменту отмены: сохраняется истечение, а отмена — успех (решение 3).
                    await EndAsync(scope, snapshot, booking, deadline, decision, initiatorId: null, token);
                    break;
                case BookingRuleOutcome.NoChange:
                    break;
                default:
                    throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у отмены.");
            }

            return ScenarioResult.Ok();
        }, ct);

    /// <inheritdoc />
    public async Task<DueRunReport> ProcessDueDeadlinesAsync(CancellationToken ct)
    {
        var due = await scheduler.GetDueAsync(SchedulerJobType.BookingDeadline, time.GetUtcNow(), ct);
        int handled = 0, skipped = 0, failed = 0;
        foreach (var trigger in due.Take(Math.Max(1, options.Value.DueBatchSize)))
        {
            using var logScope = logScopes.Begin(jobId: trigger.Id.ToString());
            try
            {
                var outcome = await ProcessDeadlineAsync(trigger.Id, ct);
                if (outcome == DueItemOutcome.Handled)
                    handled++;
                else
                    skipped++;
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                failed++;
                log.Log(LogSeverity.Error, new LogEntry(
                    "booking.deadline-failed",
                    "Срок брони не обработан; задание остаётся ожидающим и повторится"), e);
            }
        }

        return new DueRunReport(handled, skipped, failed);
    }

    /// <summary>Одно задание срока в своей транзакции: задание перечитывается под блокировкой парковки.</summary>
    private async Task<DueItemOutcome> ProcessDeadlineAsync(Guid triggerId, CancellationToken ct)
    {
        var result = await runner.RunAsync<DueItemOutcome>("bookings.deadline", async (scope, token) =>
        {
            var trigger = await scheduler.GetByIdAsync(triggerId, token);
            if (trigger is null || !trigger.IsDue(scope.Now))
                return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Skipped);

            var snapshot = await snapshots.ReadForChangeAsync(token);
            var booking = snapshot.FindBooking(trigger.TargetId)
                ?? await bookings.GetByIdAsync(trigger.TargetId, token)
                ?? throw new InvalidOperationException($"Брони задания срока {trigger.Id} нет в БД.");
            var deadline = new StageDeadline(trigger, trigger.RunAt);
            var decision = rules.OnDeadline(booking, snapshot.BookingState(booking.CreatedAt), deadline.DueAt, scope.Now);
            switch (decision.Outcome)
            {
                case BookingRuleOutcome.OfferExtension:
                    await OfferExtensionAsync(scope, snapshot.Parking, booking, deadline, decision, token);
                    break;
                case BookingRuleOutcome.Expire:
                    await EndAsync(scope, snapshot, booking, deadline, decision, initiatorId: null, token);
                    break;
                case BookingRuleOutcome.NoChange:
                    // Устаревший срок: бронь уже не ждёт прибытия — задание только помечается обработанным.
                    trigger.MarkHandled();
                    break;
                default:
                    throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у срока брони.");
            }

            return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Handled);
        }, ct);
        return result.Data;
    }

    /// <summary>
    /// Срок первого часа: брони предлагается продление, задание срока заменяется заданием на конец окна ответа,
    /// владельцу уходит предложение.
    /// </summary>
    private async Task OfferExtensionAsync(
        ScenarioScope scope,
        Parking parking,
        Booking booking,
        StageDeadline deadline,
        BookingDecision decision,
        CancellationToken ct)
    {
        var previous = booking.Status;
        booking.OfferExtension();
        var trigger = deadline.Trigger!;
        trigger.MarkHandled();
        await lifecycle.ReplaceDeadlineAsync(trigger, decision.NextCheckAt!.Value, ct);
        var eventKey = EventKeys.Booking(booking.Id, decision.Outcome, deadline.DueAt);
        var historyId = await history.RecordBookingAsync(scope, parking.Id, new BookingHistoryEvent(
            HistoryActionType.BookingExtensionOffered,
            HistoryStatus.Succeeded,
            eventKey,
            InitiatorId: null,
            booking.Id,
            previous,
            booking.Status), ct);
        await notifications.AddForBookingAsync(scope, booking, decision, parking, eventKey, historyId, ct);
    }

    /// <summary>Отмена или истечение брони; снятое скрытое закрепление получает виртуальная очередь.</summary>
    private async Task EndAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        Booking booking,
        StageDeadline deadline,
        BookingDecision decision,
        Guid? initiatorId,
        CancellationToken ct)
    {
        if (await lifecycle.EndAsync(scope, snapshot.Parking, booking, deadline, decision, initiatorId, ct))
            spotChanges.ReleaseHold(scope, snapshot);
    }

    /// <summary>
    /// Своя бронь парковки MVP: из снимка, а окончившаяся — из БД. Чужая, неизвестная или с другой парковки —
    /// <see langword="null"/>.
    /// </summary>
    private async Task<Booking?> FindOwnBookingAsync(
        ParkingSnapshot snapshot,
        Guid userId,
        Guid bookingId,
        CancellationToken ct)
    {
        var booking = snapshot.FindBooking(bookingId) ?? await bookings.GetByIdAsync(bookingId, ct);
        return booking is not null && booking.UserId == userId && booking.ParkingId == snapshot.Parking.Id
            ? booking
            : null;
    }

    /// <summary>Код отказа правила брони; у «Мест нет» — с запасной парковкой.</summary>
    private static ScenarioError ToError(BookingRejection rejection, Parking parking) => rejection switch
    {
        BookingRejection.AlreadyActive => new ScenarioError(CoordinationErrorCodes.BookingAlreadyActive),
        BookingRejection.AlreadyOccupying => new ScenarioError(CoordinationErrorCodes.AlreadyOccupying),
        BookingRejection.NoSpots => new ScenarioError(CoordinationErrorCodes.NoSpots, parking.AlternativeAddress),
        BookingRejection.ExtensionNotOffered => new ScenarioError(CoordinationErrorCodes.ExtensionNotOffered),
        BookingRejection.ExtensionAlreadyUsed => new ScenarioError(CoordinationErrorCodes.ExtensionAlreadyUsed),
        BookingRejection.InvalidState => new ScenarioError(CoordinationErrorCodes.BookingNotActive),
        _ => throw new InvalidOperationException($"Неизвестный отказ брони {rejection}.")
    };
}
