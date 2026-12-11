namespace ParkMark.BusinessLogic.Notifications;

/// <summary>Исход правила повтора доставки.</summary>
public enum DeliveryRetryOutcome
{
    /// <summary>Доставку нужно повторить в <see cref="DeliveryRetryDecision.RetryAt"/>.</summary>
    Retry,

    /// <summary>Попытки исчерпаны: уведомление нужно пометить недоставленным.</summary>
    Undelivered,

    /// <summary>Доставка уже завершена: уведомление отправлено, прочитано или уже не доставлено.</summary>
    NoChange
}

/// <summary>
/// Решение о повторе доставки. <see cref="RetryAt"/> задан только для <see cref="DeliveryRetryOutcome.Retry"/> и
/// становится сроком задания повтора (<c>ScheduledTrigger.ForNotificationRetry</c>); для
/// <see cref="DeliveryRetryOutcome.Undelivered"/> координация вызывает <c>Notification.MarkUndelivered</c>.
/// </summary>
public sealed class DeliveryRetryDecision
{
    private DeliveryRetryDecision(DeliveryRetryOutcome outcome, Guid notificationId, int failedAttempts, DateTimeOffset? retryAt)
    {
        Outcome = outcome;
        NotificationId = notificationId;
        FailedAttempts = failedAttempts;
        RetryAt = retryAt;
    }

    /// <summary>Исход решения.</summary>
    public DeliveryRetryOutcome Outcome { get; }

    /// <summary>Уведомление, о доставке которого принято решение.</summary>
    public Guid NotificationId { get; }

    /// <summary>Число неудачных попыток доставки, учтённых в уведомлении.</summary>
    public int FailedAttempts { get; }

    /// <summary>Срок повтора; задан только для <see cref="DeliveryRetryOutcome.Retry"/>.</summary>
    public DateTimeOffset? RetryAt { get; }

    /// <summary>Доставку повторить в <paramref name="retryAt"/>.</summary>
    public static DeliveryRetryDecision Retry(Guid notificationId, int failedAttempts, DateTimeOffset retryAt) =>
        new(DeliveryRetryOutcome.Retry, notificationId, failedAttempts, retryAt);

    /// <summary>Попытки исчерпаны: уведомление не доставлено.</summary>
    public static DeliveryRetryDecision Undelivered(Guid notificationId, int failedAttempts) =>
        new(DeliveryRetryOutcome.Undelivered, notificationId, failedAttempts, null);

    /// <summary>Доставка уже завершена: ничего менять не нужно.</summary>
    public static DeliveryRetryDecision NoChange(Guid notificationId, int failedAttempts) =>
        new(DeliveryRetryOutcome.NoChange, notificationId, failedAttempts, null);
}
