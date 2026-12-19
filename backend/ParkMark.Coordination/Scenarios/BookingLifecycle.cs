using ParkMark.BusinessLogic.Bookings;
using ParkMark.Coordination.History;
using ParkMark.Coordination.Notifications;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Срок текущей стадии брони и задание, которое его держит.</summary>
/// <param name="Trigger">Ожидающее задание срока или <see langword="null"/>, если бронь уже не ждёт прибытия.</param>
/// <param name="DueAt">Срок стадии; у брони, которая не ждёт прибытия, — время окончания или момент команды.</param>
internal sealed record StageDeadline(ScheduledTrigger? Trigger, DateTimeOffset DueAt);

/// <summary>
/// Жизненный цикл брони в транзакции вызывающего сценария: у брони, ожидающей прибытия, ровно одно ожидающее задание
/// срока и, если правила его назвали, задание напоминания; отмена и истечение снимают оба, пишут историю и уведомление;
/// завершение назначенной брони пишет историю.
/// Переход по сроку применяется одним путём для задания срока, команды и перераспределения. Снятое скрытое
/// закрепление перераспределяет вызывающий.
/// </summary>
internal sealed class BookingLifecycle(
    ISchedulerRepository scheduler,
    IBookingRules rules,
    IHistoryRecorder history,
    INotificationOutbox notifications)
{
    /// <summary>
    /// Срок текущей стадии: срок ожидающего задания брони. Бронь ждёт прибытия, а задания нет, — нарушено «одно
    /// ожидающее задание», это ошибка координации.
    /// </summary>
    public async Task<StageDeadline> GetStageDeadlineAsync(Booking booking, DateTimeOffset now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);
        if (!booking.IsPendingArrival)
            return new StageDeadline(null, booking.EndedAt ?? now);

        var trigger = await scheduler.GetPendingBookingDeadlineAsync(booking.Id, ct)
            ?? throw new InvalidOperationException($"У ожидающей брони {booking.Id} нет задания срока.");
        return new StageDeadline(trigger, trigger.RunAt);
    }

    /// <summary>Ставит первое задание срока новой брони.</summary>
    public Task ScheduleDeadlineAsync(Guid bookingId, DateTimeOffset runAt, CancellationToken ct) =>
        scheduler.AddAsync(ScheduledTrigger.ForBookingDeadline(bookingId, runAt), ct);

    /// <summary>
    /// Ставит задание напоминания о сроке новой стадии, если правила назвали его момент
    /// (<see cref="BookingDecision.ReminderAt"/>): у короткой стадии у полуночи напоминания нет. Напоминание о прежнем
    /// сроке, если оно ещё ждёт, снимается: у брони не больше одного ожидающего напоминания.
    /// </summary>
    public async Task ScheduleReminderAsync(Guid bookingId, BookingDecision decision, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);
        await CancelReminderAsync(bookingId, ct);
        if (decision.ReminderAt is { } remindAt)
            await scheduler.AddAsync(ScheduledTrigger.ForBookingReminder(bookingId, remindAt), ct);
    }

    /// <summary>
    /// Снимает ожидающее задание напоминания брони, которая перестала ждать (прибытие, отмена, истечение). Если задание
    /// не снято, правило напоминания всё равно ничего не даст: бронь не ждёт.
    /// </summary>
    public async Task CancelReminderAsync(Guid bookingId, CancellationToken ct) =>
        (await scheduler.GetPendingBookingReminderAsync(bookingId, ct))?.Cancel();

    /// <summary>Заменяет прежнее задание срока, уже закрытое моделью, заданием на <paramref name="runAt"/>.</summary>
    public Task ReplaceDeadlineAsync(ScheduledTrigger previous, DateTimeOffset runAt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(previous);
        return scheduler.ReplaceBookingDeadlineAsync(
            previous, ScheduledTrigger.ForBookingDeadline(previous.TargetId, runAt), ct);
    }

    /// <summary>
    /// Применяет переход по сроку стадии — так же, как задание срока: предложение продления сохраняется, задание срока
    /// заменяется заданием на конец окна ответа, а уведомление с предложением ставится в конце сценария, только если
    /// бронь к этому моменту всё ещё ждёт ответа (отменённой в том же сценарии «Мест нет» брони предложение не нужно);
    /// истечение — как <see cref="EndAsync"/> без инициатора. Возвращает <see langword="true"/>, если истечение сняло скрытое закрепление.
    /// </summary>
    public async Task<bool> ApplyDueAsync(
        ScenarioScope scope,
        Parking parking,
        Booking booking,
        StageDeadline deadline,
        BookingDecision decision,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);
        switch (decision.Outcome)
        {
            case BookingRuleOutcome.OfferExtension:
                var (eventKey, historyId) = await RecordOfferAsync(scope, parking, booking, deadline, ct);
                await ReplaceDeadlineAsync(deadline.Trigger!, decision.NextCheckAt!.Value, ct);
                // О наступившем сроке сообщает само предложение: напоминание о нём больше не нужно.
                await CancelReminderAsync(booking.Id, ct);
                scope.BeforeCommit(token => booking.Status == BookingStatus.ExtensionOffered
                    ? notifications.AddForBookingAsync(scope, booking, decision, parking, eventKey, historyId, token)
                    : Task.CompletedTask);
                return false;
            case BookingRuleOutcome.Expire:
                return await EndAsync(scope, parking, booking, deadline, decision, initiatorId: null, ct);
            default:
                throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у срока брони.");
        }
    }

    /// <summary>
    /// Применяет наступившие сроки всех ожидающих броней снимка тем же путём, что задание срока (Р7): перед
    /// перераспределением бронь с прошедшим сроком истекает, а не получает место или отмену «Мест нет». Задание срока,
    /// пришедшее позже, видит уже применённый переход и ничего не делает. Один раз на сценарий. Бронь без ожидающего
    /// задания срока (нарушено «одно ожидающее задание») пропускается: чужая испорченная бронь не должна ронять
    /// сценарий, её ошибка проявится в её собственных командах. Возвращает <see langword="true"/>, если истечение сняло
    /// скрытое закрепление. <paramref name="exceptBookingId"/> — бронь команды: её срок применяет её собственное правило.
    /// </summary>
    public async Task<bool> ApplyDueDeadlinesAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        CancellationToken ct,
        Guid? exceptBookingId = null)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!scope.MarkDueDeadlinesApplied())
            return false;

        var holdReleased = false;
        var pending = snapshot.Bookings
            .Where(booking => booking.IsPendingArrival && booking.Id != exceptBookingId)
            .ToArray();
        foreach (var booking in pending)
        {
            if (await scheduler.GetPendingBookingDeadlineAsync(booking.Id, ct) is not { } trigger)
                continue;

            var deadline = new StageDeadline(trigger, trigger.RunAt);
            var decision = rules.OnDeadline(booking, snapshot.BookingState(booking.CreatedAt), deadline.DueAt, scope.Now);
            if (decision.Outcome != BookingRuleOutcome.NoChange)
                holdReleased |= await ApplyDueAsync(scope, snapshot.Parking, booking, deadline, decision, ct);
        }

        return holdReleased;
    }

    /// <summary>
    /// Если решение команды застало наступившее, но не сохранённое предложение продления
    /// (<see cref="BookingDecision.SavesDueOffer"/>), сохраняет его через <see cref="RecordOfferAsync"/> без
    /// уведомления: сотрудник уже действует. Вызывается до применения решения.
    /// </summary>
    public async Task SaveDueOfferAsync(
        ScenarioScope scope,
        Parking parking,
        Booking booking,
        StageDeadline deadline,
        BookingDecision decision,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (decision.SavesDueOffer)
            await RecordOfferAsync(scope, parking, booking, deadline, ct);
    }

    /// <summary>
    /// Сохраняет наступившее предложение продления: переход модели, задание срока первого часа помечается обработанным,
    /// пишется история без инициатора. Новое задание срока и уведомление ставит вызывающий: задание срока — на конец
    /// окна ответа с предложением владельцу, продление — на срок продления без предложения (сотрудник уже ответил).
    /// Возвращает ключ события и запись истории предложения.
    /// </summary>
    public async Task<(string EventKey, Guid? HistoryId)> RecordOfferAsync(
        ScenarioScope scope,
        Parking parking,
        Booking booking,
        StageDeadline deadline,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(parking);
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(deadline);

        var previous = booking.Status;
        booking.OfferExtension();
        var trigger = deadline.Trigger
            ?? throw new InvalidOperationException($"У ожидающей брони {booking.Id} нет задания срока.");
        trigger.MarkHandled();
        var eventKey = EventKeys.Booking(booking.Id, BookingRuleOutcome.OfferExtension, deadline.DueAt);
        var historyId = await history.RecordBookingAsync(scope, parking.Id, new BookingHistoryEvent(
            HistoryActionType.BookingExtensionOffered,
            HistoryStatus.Succeeded,
            eventKey,
            InitiatorId: null,
            booking.Id,
            previous,
            booking.Status), ct);
        return (eventKey, historyId);
    }

    /// <summary>
    /// Применяет отмену или истечение брони: сначала наступившее предложение, если решение просит его сохранить, затем
    /// переход модели, снятие задания срока (отмена — Cancel, истечение — Handled) и историю. Истечение, отмена
    /// администратором и отмена «Мест нет» уведомляют владельца. Возвращает
    /// <see langword="true"/>, если у брони было скрытое закрепление.
    /// </summary>
    public async Task<bool> EndAsync(
        ScenarioScope scope,
        Parking parking,
        Booking booking,
        StageDeadline deadline,
        BookingDecision decision,
        Guid? initiatorId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(parking);
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(deadline);
        ArgumentNullException.ThrowIfNull(decision);

        var hadHold = booking.HeldSpotId is not null;
        await SaveDueOfferAsync(scope, parking, booking, deadline, decision, ct);
        var previous = booking.Status;
        HistoryActionType action;
        switch (decision.Outcome)
        {
            case BookingRuleOutcome.Cancel:
                // Задание, уже обработанное сохранённым предложением, отмена не трогает.
                booking.Cancel(decision.EndReason!.Value, scope.Now);
                deadline.Trigger?.Cancel();
                action = HistoryActionType.BookingCancelled;
                break;
            case BookingRuleOutcome.Expire:
                booking.Expire(scope.Now);
                deadline.Trigger?.MarkHandled();
                action = HistoryActionType.BookingExpired;
                break;
            default:
                throw new InvalidOperationException($"Решение {decision.Outcome} не завершает бронь.");
        }

        await CancelReminderAsync(booking.Id, ct);

        var eventKey = EventKeys.Booking(booking.Id, decision.Outcome, deadline.DueAt);
        var historyId = await history.RecordBookingAsync(scope, parking.Id, new BookingHistoryEvent(
            action, HistoryStatus.Succeeded, eventKey, initiatorId, booking.Id, previous, booking.Status), ct);
        await notifications.AddForBookingAsync(scope, booking, decision, parking, eventKey, historyId, ct);
        return hadHold;
    }

    /// <summary>
    /// Применяет правило отмены брони, в том числе при занятии места через «Занял». Отмену записывает от имени
    /// <paramref name="initiatorId"/>, истечение к моменту запроса записывает без инициатора, повтор ничего не
    /// меняет. Возвращает <see langword="true"/>, если окончание брони сняло её скрытое закрепление.
    /// </summary>
    public Task<bool> ApplyCancelAsync(
        ScenarioScope scope,
        Parking parking,
        Booking booking,
        StageDeadline deadline,
        BookingDecision decision,
        Guid initiatorId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);
        return decision.Outcome switch
        {
            BookingRuleOutcome.Cancel => EndAsync(scope, parking, booking, deadline, decision, initiatorId, ct),
            // Бронь истекла к моменту отмены: сохраняется истечение, а отмена — успех (решение 3).
            BookingRuleOutcome.Expire => EndAsync(scope, parking, booking, deadline, decision, initiatorId: null, ct),
            BookingRuleOutcome.NoChange => Task.FromResult(false),
            var outcome => throw new InvalidOperationException($"Решение {outcome} не бывает у отмены.")
        };
    }

    /// <summary>
    /// Завершает назначенную бронь, место которой освобождено: переход модели и история BookingCompleted. Это
    /// завершение, а не отмена; уведомления правила не дают.
    /// </summary>
    public async Task CompleteAsync(
        ScenarioScope scope,
        Parking parking,
        Booking booking,
        BookingDecision decision,
        Guid? initiatorId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(parking);
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(decision);
        if (decision.Outcome != BookingRuleOutcome.Complete)
            throw new InvalidOperationException($"Решение {decision.Outcome} не завершает назначенную бронь.");

        var previous = booking.Status;
        booking.Complete(scope.Now);
        var eventKey = EventKeys.Booking(booking.Id, decision.Outcome, scope.Now);
        var historyId = await history.RecordBookingAsync(scope, parking.Id, new BookingHistoryEvent(
            HistoryActionType.BookingCompleted,
            HistoryStatus.Succeeded,
            eventKey,
            initiatorId,
            booking.Id,
            previous,
            booking.Status), ct);
        await notifications.AddForBookingAsync(scope, booking, decision, parking, eventKey, historyId, ct);
    }
}
