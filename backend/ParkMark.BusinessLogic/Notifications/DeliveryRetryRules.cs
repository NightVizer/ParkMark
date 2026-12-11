using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Notifications;

/// <summary>
/// Реализует <see cref="IDeliveryRetryRules"/>: после неудач 1–5 повтор через 5 с, 15 с, 30 с, 60 с и 3 мин, шестая
/// неудача завершает доставку статусом «не доставлено».
/// </summary>
internal sealed class DeliveryRetryRules : IDeliveryRetryRules
{
    private static readonly IReadOnlyList<TimeSpan> RetryDelays =
    [
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromSeconds(60),
        TimeSpan.FromMinutes(3)
    ];

    private static readonly int MaxFailedAttempts = RetryDelays.Count + 1;

    /// <inheritdoc />
    public DeliveryRetryDecision OnDeliveryFailure(Notification notification, DateTimeOffset failedAt)
    {
        ArgumentNullException.ThrowIfNull(notification);

        var failedAttempts = notification.DeliveryAttempt;
        if (notification.Status != NotificationStatus.Pending)
            return DeliveryRetryDecision.NoChange(notification.Id, failedAttempts);
        if (failedAttempts < 1)
            throw new ArgumentException("Неудачная попытка доставки ещё не зарегистрирована.", nameof(notification));

        return failedAttempts >= MaxFailedAttempts
            ? DeliveryRetryDecision.Undelivered(notification.Id, failedAttempts)
            : DeliveryRetryDecision.Retry(notification.Id, failedAttempts, failedAt + RetryDelays[failedAttempts - 1]);
    }
}
