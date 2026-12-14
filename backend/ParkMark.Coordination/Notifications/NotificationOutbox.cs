using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Notifications;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Notifications;

/// <summary>
/// Исходящая очередь уведомлений: уведомления создаются в транзакции сценария по фактически применённому исходу, push
/// по ним уходит после фиксации, один раз на сценарий. Единственный вызывающий правила уведомлений.
/// </summary>
internal interface INotificationOutbox
{
    /// <summary>
    /// Создаёт уведомления владельцу брони по применённому решению <paramref name="decision"/>: предложение продления,
    /// истечение, отмена «Мест нет». Повтор события с тем же ключом второго уведомления не создаёт.
    /// </summary>
    Task AddForBookingAsync(
        ScenarioScope scope,
        Booking booking,
        BookingDecision decision,
        Parking parking,
        string eventKey,
        Guid? historyId,
        CancellationToken ct);
}

/// <summary>Реализует <see cref="INotificationOutbox"/>.</summary>
internal sealed class NotificationOutbox(
    INotificationRepository notifications,
    INotificationRules rules,
    PushDelivery delivery) : INotificationOutbox
{
    private const string PushKey = "push";

    /// <inheritdoc />
    public Task AddForBookingAsync(
        ScenarioScope scope,
        Booking booking,
        BookingDecision decision,
        Parking parking,
        string eventKey,
        Guid? historyId,
        CancellationToken ct) =>
        AddAsync(scope, rules.ForBooking(booking, decision, parking, eventKey), historyId, ct);

    private async Task AddAsync(
        ScenarioScope scope,
        IReadOnlyList<NotificationDecision> decisions,
        Guid? historyId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);

        foreach (var decision in decisions)
        {
            if (await notifications.ExistsByDedupKeyAsync(decision.RecipientId, decision.DedupKey, ct))
                continue;

            var notification = new Notification(
                decision.RecipientId,
                decision.Type,
                decision.Title,
                decision.Body,
                decision.DedupKey,
                scope.Now,
                historyId,
                decision.Reason);
            await notifications.AddAsync(notification, ct);
            scope.AddNotification(notification.Id);
        }

        if (scope.NotificationIds.Count > 0)
            scope.AfterCommitOnce(PushKey, token => delivery.DispatchAsync(scope.NotificationIds.ToArray(), token));
    }
}
