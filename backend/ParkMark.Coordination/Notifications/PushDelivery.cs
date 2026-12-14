using Microsoft.Extensions.Options;
using ParkMark.BusinessLogic.Notifications;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.ExternalChannels.Push;
using ParkMark.Models;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Notifications;

/// <summary>
/// Доставка push по уведомлениям и её повторы. Одна попытка: уведомление и подписки получателя читаются в своём
/// сценарии, push уходит вне транзакции на все активные подписки, итог записывается в своём сценарии. Доставка хотя бы
/// на одно устройство — уведомление отправлено; ни одной (в том числе без подписок) — неудача и повтор по правилам
/// повтора доставки, после шестой — недоставленное. Подписка, которую канал назвал недействительной, отзывается.
/// Каждая попытка идёт по заданию повтора; первая — по страховочному заданию, которое ставится вместе с уведомлением,
/// раньше его срока. Попытка по уже выполненному заданию устарела и неудачей не считается. Доставка «не реже одного
/// раза»: если итог попытки не записан, задание остаётся ожидающим и даёт повторный push.
/// </summary>
internal sealed class PushDelivery(
    ScenarioRunner runner,
    INotificationRepository notifications,
    IPushSubscriptionRepository subscriptions,
    ISchedulerRepository scheduler,
    IDeliveryRetryRules retryRules,
    IWebPushSender push,
    ILogContextScopeFactory logScopes,
    IOptions<CoordinationOptions> options,
    TimeProvider time,
    IAppLogger<PushDelivery> log)
{
    /// <summary>
    /// Срок страховочного задания повтора, которое ставится вместе с уведомлением: если итог первой отправки к этому
    /// сроку не записан (сбой БД, отмена запроса, остановка сервиса), доставку повторит «Запуск по времени». Это не
    /// правило повтора доставки: после записанной неудачи сроки задают правила.
    /// </summary>
    public static readonly TimeSpan FirstAttemptGuardDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Первая отправка новых уведомлений после фиксации сценария, по одному в указанном порядке, — по их страховочным
    /// заданиям, не дожидаясь срока. Сбой одного журналируется и другим не мешает; задание остаётся ожидающим.
    /// </summary>
    public async Task DispatchAsync(IReadOnlyList<PendingDelivery> deliveries, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(deliveries);

        foreach (var pending in deliveries)
        {
            try
            {
                await DeliverAsync(pending.NotificationId, pending.GuardTriggerId, beforeDue: true, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                log.Log(LogSeverity.Error, new LogEntry(
                    "push.delivery-failed",
                    "Доставка уведомления {NotificationId} не выполнена; её повторит задание повтора",
                    ("NotificationId", pending.NotificationId)), e);
            }
        }
    }

    /// <summary>Наступившие повторы доставки пачкой, каждая попытка в своих транзакциях.</summary>
    public async Task<DueRunReport> ProcessDueRetriesAsync(CancellationToken ct)
    {
        var due = await scheduler.GetDueAsync(SchedulerJobType.NotificationRetry, time.GetUtcNow(), ct);
        int handled = 0, skipped = 0, failed = 0;
        foreach (var trigger in due.Take(Math.Max(1, options.Value.DueBatchSize)))
        {
            using var logScope = logScopes.Begin(jobId: trigger.Id.ToString());
            try
            {
                var outcome = await DeliverAsync(trigger.TargetId, trigger.Id, beforeDue: false, ct);
                if (outcome == DueItemOutcome.Handled)
                    handled++;
                else
                    skipped++;
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                failed++;
                log.Log(LogSeverity.Error, new LogEntry(
                    "push.retry-failed",
                    "Повтор доставки не выполнен; задание остаётся ожидающим и повторится"), e);
            }
        }

        return new DueRunReport(handled, skipped, failed);
    }

    /// <summary>
    /// Одна попытка доставки по заданию повтора <paramref name="triggerId"/>. <paramref name="beforeDue"/> — первая
    /// отправка по страховочному заданию, раньше его срока.
    /// </summary>
    private async Task<DueItemOutcome> DeliverAsync(
        Guid notificationId,
        Guid triggerId,
        bool beforeDue,
        CancellationToken ct)
    {
        var plan = (await runner.RunAsync<DeliveryPlan>("notifications.prepare-delivery", async (scope, token) =>
        {
            var trigger = await scheduler.GetByIdAsync(triggerId, token);
            if (trigger is not { Status: SchedulerStatus.Pending } || (!beforeDue && !trigger.IsDue(scope.Now)))
                return ScenarioResult<DeliveryPlan>.Ok(DeliveryPlan.Done(DueItemOutcome.Skipped));

            var notification = await FindAsync(notificationId, token);
            if (notification.Status != NotificationStatus.Pending)
            {
                // Отправленное, прочитанное или недоставленное уведомление не повторяется.
                trigger.MarkHandled();
                return ScenarioResult<DeliveryPlan>.Ok(DeliveryPlan.Done(DueItemOutcome.Handled));
            }

            var targets = await subscriptions.GetActiveByUserIdAsync(notification.UserId, token);
            return ScenarioResult<DeliveryPlan>.Ok(DeliveryPlan.Send(ToPushMessage(notification), targets));
        }, ct)).Data!;

        if (plan.Outcome is { } done)
            return done;

        var summary = await SendAsync(plan.Message!, plan.Targets, ct);
        return (await runner.RunAsync<DueItemOutcome>("notifications.record-delivery", (scope, token) =>
            RecordAttemptAsync(scope, notificationId, triggerId, summary, token), ct)).Data;
    }

    /// <summary>Отправляет push на каждую подписку вне транзакции; сбой канала — неудачная попытка на это устройство.</summary>
    private async Task<DeliverySummary> SendAsync(
        PushMessage message,
        IReadOnlyList<PushSubscription> targets,
        CancellationToken ct)
    {
        var delivered = 0;
        var invalid = new List<SentTarget>();
        foreach (var target in targets)
        {
            PushDeliveryResult result;
            try
            {
                result = await push.SendAsync(target, message, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                log.Log(LogSeverity.Error, new LogEntry(
                    "push.send-failed",
                    "Push по уведомлению {NotificationId} не отправлен",
                    ("NotificationId", message.NotificationId)), e);
                result = PushDeliveryResult.Failed;
            }

            if (result == PushDeliveryResult.Delivered)
                delivered++;
            else if (result == PushDeliveryResult.SubscriptionInvalid)
                invalid.Add(new SentTarget(target.Id, target.Auth));
        }

        return new DeliverySummary(delivered, invalid);
    }

    /// <summary>
    /// Записывает итог попытки на текущем состоянии БД. Задание повтора уже не ожидает или уведомление уже не ждёт
    /// отправки — попытка устарела: её исход уже записан, неудача не регистрируется.
    /// </summary>
    private async Task<ScenarioResult<DueItemOutcome>> RecordAttemptAsync(
        ScenarioScope scope,
        Guid notificationId,
        Guid triggerId,
        DeliverySummary summary,
        CancellationToken ct)
    {
        var notification = await FindAsync(notificationId, ct);
        await RevokeInvalidAsync(notification.UserId, summary.Invalid, scope.Now, ct);

        var trigger = await scheduler.GetByIdAsync(triggerId, ct);
        if (trigger is not { Status: SchedulerStatus.Pending })
            return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Skipped);

        if (notification.Status != NotificationStatus.Pending)
        {
            trigger.MarkHandled();
            return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Skipped);
        }

        if (summary.Delivered > 0)
        {
            notification.MarkSent(scope.Now);
        }
        else
        {
            notification.RegisterFailedAttempt();
            var decision = retryRules.OnDeliveryFailure(notification, scope.Now);
            switch (decision.Outcome)
            {
                case DeliveryRetryOutcome.Retry:
                    await scheduler.AddAsync(
                        ScheduledTrigger.ForNotificationRetry(notification.Id, decision.RetryAt!.Value), ct);
                    break;
                case DeliveryRetryOutcome.Undelivered:
                    notification.MarkUndelivered();
                    break;
                case DeliveryRetryOutcome.NoChange:
                    break;
                default:
                    throw new InvalidOperationException($"Неизвестное решение повтора доставки {decision.Outcome}.");
            }
        }

        trigger.MarkHandled();
        return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Handled);
    }

    /// <summary>
    /// Отзывает подписки, которые канал назвал недействительными. Подписку, которая за время отправки перешла к другому
    /// пользователю или получила новые ключи, не трогает.
    /// </summary>
    private async Task RevokeInvalidAsync(
        Guid recipientId,
        IReadOnlyList<SentTarget> invalid,
        DateTimeOffset at,
        CancellationToken ct)
    {
        foreach (var target in invalid)
        {
            var subscription = await subscriptions.GetByIdAsync(target.SubscriptionId, ct);
            if (subscription is not null
                && subscription.UserId == recipientId
                && subscription.Auth == target.Auth
                && subscription.RevokedAt is null)
                subscription.Revoke(at);
        }
    }

    private async Task<Notification> FindAsync(Guid notificationId, CancellationToken ct) =>
        await notifications.GetByIdAsync(notificationId, ct)
        ?? throw new InvalidOperationException($"Уведомления {notificationId} нет в БД.");

    /// <summary>Сообщение push; адрес экрана зависит от вида уведомления.</summary>
    private static PushMessage ToPushMessage(Notification notification) =>
        new(notification.Id, notification.Type, notification.Title, notification.Body, ScreenUrl(notification.Type));

    private static string ScreenUrl(NotificationType type) => type switch
    {
        NotificationType.BookingExtensionOffered => "/extend",
        NotificationType.MoveRequested => "/move-answer",
        NotificationType.NightConfirmationRequested => "/night-check",
        _ => "/notifications"
    };

    /// <summary>
    /// Что делать с попыткой: <see cref="Outcome"/> задан — попытка закончена без отправки; иначе отправить
    /// <see cref="Message"/> на <see cref="Targets"/>.
    /// </summary>
    private sealed record DeliveryPlan(DueItemOutcome? Outcome, PushMessage? Message, IReadOnlyList<PushSubscription> Targets)
    {
        public static DeliveryPlan Done(DueItemOutcome outcome) => new(outcome, null, []);

        public static DeliveryPlan Send(PushMessage message, IReadOnlyList<PushSubscription> targets) =>
            new(null, message, targets);
    }

    /// <summary>Подписка, на которую ушёл push, и её ключ auth на момент отправки.</summary>
    private sealed record SentTarget(Guid SubscriptionId, string? Auth);

    /// <summary>Итог отправки: сколько устройств приняли push и какие подписки канал назвал недействительными.</summary>
    private sealed record DeliverySummary(int Delivered, IReadOnlyList<SentTarget> Invalid);
}
