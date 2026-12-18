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
/// на одно устройство, которое к записи итога всё ещё принадлежит получателю с тем же ключом auth, — уведомление
/// отправлено; ни одной (в том числе без подписок) — неудача и повтор по правилам повтора доставки, после шестой —
/// недоставленное. Подписка, которую канал назвал недействительной, отзывается.
/// Исполнитель резервирует задание перед отправкой. Если приложение прервалось, задание снова доступно по истечении
/// резерва. Итог от прежнего исполнителя после повторного резервирования пропускается.
/// </summary>
internal sealed class PushDelivery(
    ScenarioRunner runner,
    INotificationRepository notifications,
    IPushSubscriptionRepository subscriptions,
    ISchedulerRepository scheduler,
    IDeliveryRetryRules retryRules,
    IWebPushSender push,
    DueTriggerBatch dueBatch,
    IAppLogger<PushDelivery> log)
{
    private static readonly TimeSpan DeliveryLease = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan DeliveryBudget = TimeSpan.FromSeconds(30);

    /// <summary>Первые попытки и повторы доставки пачкой, каждая попытка в своих транзакциях.</summary>
    public Task<DueRunReport> ProcessDueRetriesAsync(CancellationToken ct) =>
        dueBatch.RunAsync(
            SchedulerJobType.NotificationRetry,
            (triggerId, notificationId, token) => DeliverAsync(notificationId, triggerId, token),
            new DueFailureLog(
                "push.retry-failed",
                "Повтор доставки не выполнен; задание остаётся ожидающим и повторится позже"),
            ct);

    /// <summary>Одна попытка доставки по заданию <paramref name="triggerId"/>.</summary>
    private async Task<DueItemOutcome> DeliverAsync(
        Guid notificationId,
        Guid triggerId,
        CancellationToken ct)
    {
        var plan = (await runner.RunAsync<DeliveryPlan>("notifications.prepare-delivery", async (scope, token) =>
        {
            var trigger = await scheduler.GetByIdAsync(triggerId, token);
            if (trigger is null || !trigger.IsDue(scope.Now))
                return ScenarioResult<DeliveryPlan>.Ok(DeliveryPlan.Done(DueItemOutcome.Skipped));

            var notification = await FindAsync(notificationId, token);
            if (notification.Status != NotificationStatus.Pending)
            {
                // Отправленное, прочитанное или недоставленное уведомление не повторяется.
                trigger.MarkHandled();
                return ScenarioResult<DeliveryPlan>.Ok(DeliveryPlan.Done(DueItemOutcome.Handled));
            }

            var expiresAt = GetPushExpiry(notification);
            if (expiresAt <= scope.Now)
            {
                notification.MarkUndelivered();
                trigger.MarkHandled();
                return ScenarioResult<DeliveryPlan>.Ok(DeliveryPlan.Done(DueItemOutcome.Handled));
            }

            var targets = await subscriptions.GetActiveByUserIdAsync(notification.UserId, token);
            // Миллисекундная точность сохраняется в PostgreSQL, чтобы сравнить резерв в следующей транзакции.
            var leaseUntil = DateTimeOffset.FromUnixTimeMilliseconds((scope.Now + DeliveryLease).ToUnixTimeMilliseconds());
            trigger.ReserveNotificationDelivery(scope.Now, leaseUntil);
            return ScenarioResult<DeliveryPlan>.Ok(DeliveryPlan.Send(ToPushMessage(notification, expiresAt), targets, leaseUntil));
        }, ct)).Data!;

        if (plan.Outcome is { } done)
            return done;

        var summary = await SendAsync(plan.Message!, plan.Targets, ct);
        return (await runner.RunAsync<DueItemOutcome>("notifications.record-delivery", (scope, token) =>
            RecordAttemptAsync(scope, notificationId, triggerId, plan.LeaseUntil, summary, token), ct)).Data;
    }

    /// <summary>Отправляет push на каждую подписку вне транзакции; сбой канала — неудачная попытка на это устройство.</summary>
    private async Task<DeliverySummary> SendAsync(
        PushMessage message,
        IReadOnlyList<PushSubscription> targets,
        CancellationToken ct)
    {
        var delivered = new List<SentTarget>();
        var invalid = new List<SentTarget>();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(DeliveryBudget);
        foreach (var target in targets)
        {
            ct.ThrowIfCancellationRequested();
            if (budget.IsCancellationRequested)
                break;

            PushDeliveryResult result;
            try
            {
                result = await push.SendAsync(target, message, budget.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && budget.IsCancellationRequested)
            {
                break;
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
                delivered.Add(new SentTarget(target.Id, target.Auth));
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
        DateTimeOffset leaseUntil,
        DeliverySummary summary,
        CancellationToken ct)
    {
        var trigger = await scheduler.GetByIdAsync(triggerId, ct);
        if (trigger is not { Status: SchedulerStatus.Pending } || trigger.DeliveryLeaseUntil != leaseUntil)
            return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Skipped);

        var notification = await FindAsync(notificationId, ct);
        await RevokeInvalidAsync(notification.UserId, summary.Invalid, scope.Now, ct);

        if (notification.Status != NotificationStatus.Pending)
        {
            trigger.MarkHandled();
            return ScenarioResult<DueItemOutcome>.Ok(DueItemOutcome.Skipped);
        }

        if (await AnyDeliveryCountsAsync(notification.UserId, summary.Delivered, ct))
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
    /// Push засчитывается доставленным только на подписку, которая и сейчас принадлежит получателю с тем же ключом auth.
    /// Подписка, за время отправки перешедшая к другому пользователю или получившая новые ключи, push со старыми ключами
    /// не расшифрует: такая попытка — неудача, и её повторит обычный повтор доставки (Р6 п.2).
    /// </summary>
    private async Task<bool> AnyDeliveryCountsAsync(
        Guid recipientId,
        IReadOnlyList<SentTarget> delivered,
        CancellationToken ct)
    {
        foreach (var target in delivered)
        {
            if (await FindUnchangedAsync(recipientId, target, ct) is not null)
                return true;
        }

        return false;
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
            var subscription = await FindUnchangedAsync(recipientId, target, ct);
            if (subscription is { RevokedAt: null })
                subscription.Revoke(at);
        }
    }

    /// <summary>
    /// Подписка, на которую ушёл push, если она и сейчас принадлежит получателю с тем же ключом auth; иначе
    /// <see langword="null"/>.
    /// </summary>
    private async Task<PushSubscription?> FindUnchangedAsync(Guid recipientId, SentTarget target, CancellationToken ct)
    {
        var subscription = await subscriptions.GetByIdAsync(target.SubscriptionId, ct);
        return subscription is not null && subscription.UserId == recipientId && subscription.Auth == target.Auth
            ? subscription
            : null;
    }

    private async Task<Notification> FindAsync(Guid notificationId, CancellationToken ct) =>
        await notifications.GetByIdAsync(notificationId, ct)
        ?? throw new InvalidOperationException($"Уведомления {notificationId} нет в БД.");

    private static DateTimeOffset? GetPushExpiry(Notification notification) =>
        notification.PushExpiresAt ?? (notification.Type switch
        {
            NotificationType.BookingExtensionOffered => notification.CreatedAt.AddMinutes(10),
            NotificationType.BookingReminder => notification.CreatedAt.AddMinutes(15),
            _ => (DateTimeOffset?)null
        });

    private static PushMessage ToPushMessage(Notification notification, DateTimeOffset? expiresAt) =>
        new(notification.Id, notification.Type, notification.Title, notification.Body,
            $"/notifications/{notification.Id:D}", expiresAt);

    /// <summary>
    /// Что делать с попыткой: <see cref="Outcome"/> задан — попытка закончена без отправки; иначе отправить
    /// <see cref="Message"/> на <see cref="Targets"/>.
    /// </summary>
    private sealed record DeliveryPlan(
        DueItemOutcome? Outcome, PushMessage? Message, IReadOnlyList<PushSubscription> Targets, DateTimeOffset LeaseUntil)
    {
        public static DeliveryPlan Done(DueItemOutcome outcome) => new(outcome, null, [], default);

        public static DeliveryPlan Send(PushMessage message, IReadOnlyList<PushSubscription> targets, DateTimeOffset leaseUntil) =>
            new(null, message, targets, leaseUntil);
    }

    /// <summary>Подписка, на которую ушёл push, и её ключ auth на момент отправки.</summary>
    private sealed record SentTarget(Guid SubscriptionId, string? Auth);

    /// <summary>Итог отправки: какие подписки приняли push и какие канал назвал недействительными.</summary>
    private sealed record DeliverySummary(IReadOnlyList<SentTarget> Delivered, IReadOnlyList<SentTarget> Invalid);
}
