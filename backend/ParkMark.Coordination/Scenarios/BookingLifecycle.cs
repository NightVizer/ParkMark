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
/// срока; отмена и истечение снимают его, пишут историю и уведомление; завершение назначенной брони пишет историю.
/// Снятое скрытое закрепление перераспределяет вызывающий.
/// </summary>
internal sealed class BookingLifecycle(
    ISchedulerRepository scheduler,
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

    /// <summary>Заменяет прежнее задание срока, уже закрытое моделью, заданием на <paramref name="runAt"/>.</summary>
    public Task ReplaceDeadlineAsync(ScheduledTrigger previous, DateTimeOffset runAt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(previous);
        return scheduler.ReplaceBookingDeadlineAsync(
            previous, ScheduledTrigger.ForBookingDeadline(previous.TargetId, runAt), ct);
    }

    /// <summary>
    /// Применяет отмену или истечение брони: переход модели, снятие задания срока (отмена — Cancel, истечение —
    /// Handled), историю и уведомление владельцу (его дают истечение и отмена «Мест нет»). Возвращает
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

        var previous = booking.Status;
        var hadHold = booking.HeldSpotId is not null;
        HistoryActionType action;
        switch (decision.Outcome)
        {
            case BookingRuleOutcome.Cancel:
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

        var eventKey = EventKeys.Booking(booking.Id, decision.Outcome, deadline.DueAt);
        var historyId = await history.RecordBookingAsync(scope, parking.Id, new BookingHistoryEvent(
            action, HistoryStatus.Succeeded, eventKey, initiatorId, booking.Id, previous, booking.Status), ct);
        await notifications.AddForBookingAsync(scope, booking, decision, parking, eventKey, historyId, ct);
        return hadHold;
    }

    /// <summary>
    /// Применяет решение правила отмены по запросу сотрудника (отмена брони или «Занял» при своей брони): отмена — от
    /// имени <paramref name="userId"/>, бронь, истёкшая к этому моменту, истекает без инициатора, повтор ничего не
    /// меняет. Возвращает <see langword="true"/>, если окончание брони сняло её скрытое закрепление.
    /// </summary>
    public Task<bool> ApplyCancelAsync(
        ScenarioScope scope,
        Parking parking,
        Booking booking,
        StageDeadline deadline,
        BookingDecision decision,
        Guid userId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);
        return decision.Outcome switch
        {
            BookingRuleOutcome.Cancel => EndAsync(scope, parking, booking, deadline, decision, userId, ct),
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
