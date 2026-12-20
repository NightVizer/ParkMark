using ParkMark.BusinessLogic.Bookings;
using ParkMark.Coordination.History;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Bookings;

/// <summary>
/// Реализует <see cref="IBookingCoordinator"/>. Команда по брони — одна транзакция под блокировкой парковки на снимке;
/// срок стадии — срок ожидающего задания. Отказ, исход которого правила требуют записать (отказ без брони, истечение
/// перед командой), фиксируется. Срок стадии, задание срока, переход по сроку (предложение продления и истечение) и
/// отмену ведёт <see cref="BookingLifecycle"/> — одним путём для задания, команды и перераспределения; продление
/// координатор применяет сам, а наступившее, но не сохранённое предложение сохраняет по решению правила (Р2, Р14).
/// Перед созданием брони и «Я приехал» наступившие сроки чужих броней применяет <see cref="ISpotChangeCoordinator"/>
/// (Р13). Задание напоминания ставится при создании и продлении; напоминание отправляет сам координатор в проходе
/// сроков после сроков — оно не меняет бронь и не пишет историю.
/// </summary>
internal sealed class BookingCoordinator(
    ScenarioRunner runner,
    ParkingSnapshotReader snapshots,
    IUserRepository users,
    IBookingRepository bookings,
    IParkingRepository parkings,
    ISchedulerRepository scheduler,
    IBookingRules rules,
    AccessGuard guard,
    BookingLifecycle lifecycle,
    BookingViews views,
    ISpotChangeCoordinator spotChanges,
    IHistoryRecorder history,
    IHistoryRepository historyEntries,
    INotificationOutbox notifications,
    DueTriggerBatch dueBatch) : IBookingCoordinator
{
    /// <inheritdoc />
    public Task<ScenarioResult<BookingView>> CreateAsync(Guid userId, CancellationToken ct) =>
        runner.RunAsync<BookingView>("bookings.create", async (scope, token) =>
        {
            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return ScenarioResult<BookingView>.Fail(CoordinationErrorCodes.Unauthenticated);

            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var parking = snapshot.Parking;
            // Р13: истёкшие по сроку брони не держат места и не считаются в лимите, даже если задание срока отстало.
            await spotChanges.ApplyDueDeadlinesAsync(scope, snapshot, exceptBookingId: null, token);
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
            await lifecycle.ScheduleReminderAsync(booking.Id, decision, token);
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
            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var booking = await FindOwnBookingAsync(snapshot, userId, bookingId, token);
            if (booking is null)
                return ScenarioResult<BookingView>.Fail(CoordinationErrorCodes.BookingNotFound);

            var deadline = await lifecycle.GetStageDeadlineAsync(booking, scope.Now, token);
            var decision = rules.Extend(booking, snapshot.BookingState(booking.CreatedAt), deadline.DueAt, scope.Now);
            switch (decision.Outcome)
            {
                case BookingRuleOutcome.Extend:
                    var trigger = deadline.Trigger!;
                    // Предложение наступило, но обработчик срока его ещё не сохранил (Р2): сохраняется сейчас.
                    await lifecycle.SaveDueOfferAsync(scope, snapshot.Parking, booking, deadline, decision, token);
                    trigger.Cancel();
                    var previous = booking.Status;
                    booking.Extend();
                    var extendedUntil = decision.NextCheckAt!.Value;
                    await lifecycle.ReplaceDeadlineAsync(trigger, extendedUntil, token);
                    await lifecycle.ScheduleReminderAsync(booking.Id, decision, token);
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
            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var booking = await FindOwnBookingAsync(snapshot, userId, bookingId, token);
            if (booking is null)
                return ScenarioResult<ArrivalView>.Fail(CoordinationErrorCodes.BookingNotFound);

            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return ScenarioResult<ArrivalView>.Fail(CoordinationErrorCodes.Unauthenticated);

            // Р13: место, которое держит чужая бронь с прошедшим сроком, сначала освобождается и уходит очереди.
            if (booking.IsPendingArrival)
                await spotChanges.ApplyDueDeadlinesAsync(scope, snapshot, booking.Id, token);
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
    /// Прибытие с местом: наступившее предложение сохраняется, если решение просит, бронь назначается, прежнее задание
    /// срока снимается, в историю пишется BookingAssigned, затем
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
        await lifecycle.SaveDueOfferAsync(scope, snapshot.Parking, booking, deadline, decision, ct);
        var previous = booking.Status;
        var previousHeldSpotId = booking.HeldSpotId;
        var spotId = decision.SpotId!.Value;
        booking.AssignOnArrival(spotId, scope.Now);
        deadline.Trigger!.Cancel();
        await lifecycle.CancelReminderAsync(booking.Id, ct);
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
            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var booking = await FindOwnBookingAsync(snapshot, userId, bookingId, token);
            if (booking is null)
                return ScenarioResult.Fail(CoordinationErrorCodes.BookingNotFound);

            return await CancelBookingAsync(scope, snapshot, booking, userId, BookingEndReason.UserRequested, token);
        }, ct);

    /// <inheritdoc />
    public Task<ScenarioResult> CancelByAdminAsync(Guid adminId, Guid bookingId, CancellationToken ct) =>
        runner.RunAsync("admin-bookings.cancel", async (scope, token) =>
        {
            if (await guard.FindAdminAsync(adminId, token) is null)
                return ScenarioResult.Fail(CoordinationErrorCodes.Forbidden);

            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var booking = await FindParkingBookingAsync(snapshot, bookingId, token);
            if (booking is null)
                return ScenarioResult.Fail(CoordinationErrorCodes.BookingNotFound);

            if (booking.Status is BookingStatus.Assigned or BookingStatus.Completed)
                return ScenarioResult.Fail(CoordinationErrorCodes.BookingNotActive);

            return await CancelBookingAsync(scope, snapshot, booking, adminId, BookingEndReason.AdminRequested, token);
        }, ct);

    private async Task<ScenarioResult> CancelBookingAsync(
        ScenarioScope scope, ParkingSnapshot snapshot, Booking booking, Guid initiatorId, BookingEndReason reason,
        CancellationToken ct)
    {
        var deadline = await lifecycle.GetStageDeadlineAsync(booking, scope.Now, ct);
        var decision = rules.Cancel(booking, snapshot.BookingState(booking.CreatedAt), deadline.DueAt, scope.Now, reason);
        if (await lifecycle.ApplyCancelAsync(scope, snapshot.Parking, booking, deadline, decision, initiatorId, ct))
            await spotChanges.ReleaseHoldAsync(scope, snapshot, ct);

        return ScenarioResult.Ok();
    }

    /// <inheritdoc />
    public async Task<DueRunReport> ProcessDueDeadlinesAsync(CancellationToken ct)
    {
        // Сначала сроки: наступивший срок снимает напоминание о нём, опоздавшее напоминание не уходит.
        var deadlines = await dueBatch.RunAsync(
            SchedulerJobType.BookingDeadline,
            (triggerId, _, token) => ProcessDeadlineAsync(triggerId, token),
            new DueFailureLog(
                "booking.deadline-failed",
                "Срок брони не обработан; задание остаётся ожидающим и повторится позже"),
            ct);
        var reminders = await ProcessDueRemindersAsync(ct);
        return new DueRunReport(
            deadlines.Handled + reminders.Handled,
            deadlines.Skipped + reminders.Skipped,
            deadlines.Failed + reminders.Failed);
    }

    /// <summary>Наступившие напоминания о бронях пачкой, каждое задание в своей транзакции.</summary>
    private Task<DueRunReport> ProcessDueRemindersAsync(CancellationToken ct) =>
        dueBatch.RunAsync(
            SchedulerJobType.BookingReminder,
            (triggerId, _, token) => ProcessReminderAsync(triggerId, token),
            new DueFailureLog(
                "booking.reminder-failed",
                "Напоминание о брони не отправлено; задание остаётся ожидающим и повторится позже"),
            ct);

    /// <summary>
    /// Одно задание напоминания в своей транзакции: задание перечитывается под блокировкой парковки, правило решает по
    /// текущему сроку стадии. Напоминание ссылается на последнюю запись истории брони — по ней уведомление показывает
    /// бронь. Ключ события — бронь и срок, поэтому одно напоминание на срок.
    /// </summary>
    private async Task<DueItemOutcome> ProcessReminderAsync(Guid triggerId, CancellationToken ct)
    {
        var result = await runner.RunAsync<DueItemOutcome>("bookings.reminder", async (scope, token) =>
        {
            var trigger = await scheduler.GetByIdAsync(triggerId, token);
            if (trigger is null || !trigger.IsDue(scope.Now))
                return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Skipped);

            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var booking = snapshot.FindBooking(trigger.TargetId)
                ?? await bookings.GetByIdAsync(trigger.TargetId, token)
                ?? throw new InvalidOperationException($"Брони задания напоминания {trigger.Id} нет в БД.");
            var deadline = await lifecycle.GetStageDeadlineAsync(booking, scope.Now, token);
            var state = snapshot.BookingState(booking.CreatedAt);
            var decision = rules.OnReminder(booking, state, deadline.DueAt, scope.Now);
            trigger.MarkHandled();
            switch (decision.Outcome)
            {
                case BookingRuleOutcome.Remind:
                    var eventKey = EventKeys.Booking(booking.Id, decision.Outcome, deadline.DueAt);
                    var historyId = await historyEntries.GetLatestBookingEntryIdAsync(booking.Id, token);
                    await notifications.AddForBookingAsync(
                        scope, booking, decision, snapshot.Parking, eventKey, historyId, token);
                    break;
                case BookingRuleOutcome.NoChange:
                    // Бронь уже не ждёт, срок наступил или сменился: задание только закрывается.
                    break;
                default:
                    throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у напоминания.");
            }

            return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Handled);
        }, ct);
        return result.Data;
    }

    /// <summary>Одно задание срока в своей транзакции: задание перечитывается под блокировкой парковки.</summary>
    private async Task<DueItemOutcome> ProcessDeadlineAsync(Guid triggerId, CancellationToken ct)
    {
        var result = await runner.RunAsync<DueItemOutcome>("bookings.deadline", async (scope, token) =>
        {
            var trigger = await scheduler.GetByIdAsync(triggerId, token);
            if (trigger is null || !trigger.IsDue(scope.Now))
                return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Skipped);

            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var booking = snapshot.FindBooking(trigger.TargetId)
                ?? await bookings.GetByIdAsync(trigger.TargetId, token)
                ?? throw new InvalidOperationException($"Брони задания срока {trigger.Id} нет в БД.");
            var deadline = new StageDeadline(trigger, trigger.RunAt);
            var decision = rules.OnDeadline(booking, snapshot.BookingState(booking.CreatedAt), deadline.DueAt, scope.Now);
            switch (decision.Outcome)
            {
                case BookingRuleOutcome.OfferExtension or BookingRuleOutcome.Expire:
                    if (await lifecycle.ApplyDueAsync(scope, snapshot.Parking, booking, deadline, decision, token))
                        await spotChanges.ReleaseHoldAsync(scope, snapshot, token);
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
            await spotChanges.ReleaseHoldAsync(scope, snapshot, ct);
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
        var booking = await FindParkingBookingAsync(snapshot, bookingId, ct);
        return booking?.UserId == userId ? booking : null;
    }

    private async Task<Booking?> FindParkingBookingAsync(ParkingSnapshot snapshot, Guid bookingId, CancellationToken ct)
    {
        var booking = snapshot.FindBooking(bookingId) ?? await bookings.GetByIdAsync(bookingId, ct);
        return booking?.ParkingId == snapshot.Parking.Id ? booking : null;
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
