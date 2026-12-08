using ParkMark.BusinessLogic.Notifications;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Notifications;

/// <summary>
/// Проверяет повтор доставки через контракт <see cref="IDeliveryRetryRules"/>: после неудач 1–5 повтор через 5 с, 15 с,
/// 30 с, 60 с и 3 мин, шестая неудача — «не доставлено»; завершённая доставка не меняется.
/// </summary>
public sealed class DeliveryRetryRulesTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FailedAt = new(2026, 12, 7, 10, 5, 0, TimeSpan.Zero);

    private readonly IDeliveryRetryRules _rules = BusinessLogicServices.Get<IDeliveryRetryRules>();

    /// <summary>Ожидающее отправки уведомление с указанным числом зарегистрированных неудачных попыток.</summary>
    private static Notification Pending(int failedAttempts)
    {
        var notification = new Notification(
            Guid.NewGuid(), NotificationType.BookingEnded, "Бронь окончена", "Текст", "event:BookingEnded:user", CreatedAt);
        for (var attempt = 0; attempt < failedAttempts; attempt++)
            notification.RegisterFailedAttempt();
        return notification;
    }

    /// <summary>Проверяет точные интервалы повтора после каждой из первых пяти неудач.</summary>
    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 15)]
    [InlineData(3, 30)]
    [InlineData(4, 60)]
    [InlineData(5, 180)]
    public void FailureSchedulesRetryAfterExactDelay(int failedAttempts, int delaySeconds)
    {
        var notification = Pending(failedAttempts);

        var decision = _rules.OnDeliveryFailure(notification, FailedAt);

        Assert.Equal(DeliveryRetryOutcome.Retry, decision.Outcome);
        Assert.Equal(notification.Id, decision.NotificationId);
        Assert.Equal(failedAttempts, decision.FailedAttempts);
        Assert.Equal(FailedAt.AddSeconds(delaySeconds), decision.RetryAt);
    }

    /// <summary>Проверяет, что шестая неудачная попытка завершает доставку статусом «не доставлено» без повтора.</summary>
    [Fact]
    public void SixthFailureMarksUndelivered()
    {
        var notification = Pending(6);

        var decision = _rules.OnDeliveryFailure(notification, FailedAt);

        Assert.Equal(DeliveryRetryOutcome.Undelivered, decision.Outcome);
        Assert.Equal(notification.Id, decision.NotificationId);
        Assert.Equal(6, decision.FailedAttempts);
        Assert.Null(decision.RetryAt);
    }

    /// <summary>
    /// Проверяет, что всего попыток доставки шесть: первая отправка и пять повторов, а после шестой неудачи повтора нет.
    /// </summary>
    [Fact]
    public void DeliveryGetsSixAttemptsInTotal()
    {
        var notification = Pending(0);
        var outcomes = new List<DeliveryRetryOutcome>();

        for (var attempt = 1; attempt <= 6; attempt++)
        {
            notification.RegisterFailedAttempt();
            outcomes.Add(_rules.OnDeliveryFailure(notification, FailedAt).Outcome);
        }

        Assert.Equal(
            [
                DeliveryRetryOutcome.Retry, DeliveryRetryOutcome.Retry, DeliveryRetryOutcome.Retry,
                DeliveryRetryOutcome.Retry, DeliveryRetryOutcome.Retry, DeliveryRetryOutcome.Undelivered
            ],
            outcomes);
    }

    /// <summary>Проверяет, что неудача уже отправленного уведомления ничего не меняет.</summary>
    [Fact]
    public void SentNotificationGivesNoChange()
    {
        var notification = Pending(2);
        notification.MarkSent(FailedAt);

        var decision = _rules.OnDeliveryFailure(notification, FailedAt);

        Assert.Equal(DeliveryRetryOutcome.NoChange, decision.Outcome);
        Assert.Equal(notification.Id, decision.NotificationId);
        Assert.Null(decision.RetryAt);
    }

    /// <summary>Проверяет, что неудача уже недоставленного уведомления ничего не меняет.</summary>
    [Fact]
    public void UndeliveredNotificationGivesNoChange()
    {
        var notification = Pending(6);
        notification.MarkUndelivered();

        var decision = _rules.OnDeliveryFailure(notification, FailedAt);

        Assert.Equal(DeliveryRetryOutcome.NoChange, decision.Outcome);
        Assert.Null(decision.RetryAt);
    }

    /// <summary>
    /// Проверяет, что вызов без зарегистрированной неудачи — несогласованные факты: правило получает уведомление только
    /// после регистрации неудачной попытки.
    /// </summary>
    [Fact]
    public void PendingNotificationWithoutRegisteredFailureIsRejected()
    {
        var notification = Pending(0);

        Assert.Throws<ArgumentException>(() => _rules.OnDeliveryFailure(notification, FailedAt));
    }
}
