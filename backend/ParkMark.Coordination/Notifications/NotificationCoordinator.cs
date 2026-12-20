using Microsoft.Extensions.Options;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess;
using ParkMark.DataAccess.Interfaces;
using ParkMark.ExternalChannels.Notifications;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Notifications;

/// <summary>
/// Реализует <see cref="INotificationCoordinator"/>. Создание уведомлений — <see cref="INotificationOutbox"/>,
/// доставка и повторы — <see cref="PushDelivery"/>, правило подписки — <see cref="PushSubscriptionStore"/>. Чтение
/// списка и уведомления идёт без транзакции; прочтение и подписка — сценарии под блокировкой парковки.
/// </summary>
internal sealed class NotificationCoordinator(
    ScenarioRunner runner,
    INotificationRepository notifications,
    PushSubscriptionStore subscriptions,
    PushDelivery delivery,
    INotificationUpdatePublisher updates,
    IHistoryRepository history,
    IBookingRepository bookings,
    IParkingRepository parkings,
    IOptions<CoordinationOptions> options) : INotificationCoordinator
{
    /// <inheritdoc />
    public async Task<ScenarioResult<PageView<NotificationView>>> ListAsync(
        Guid userId,
        string? cursor,
        int? limit,
        CancellationToken ct)
    {
        var pageLimit = limit ?? options.Value.DefaultPageLimit;
        if (pageLimit < 1)
            return ScenarioResult<PageView<NotificationView>>.Fail(CoordinationErrorCodes.ValidationFailed);

        RepositoryPage<Notification> page;
        try
        {
            page = await notifications.GetByUserIdAsync(
                userId, cursor, Math.Min(pageLimit, options.Value.MaxPageLimit), ct);
        }
        catch (ArgumentException e) when (e.ParamName == "cursor")
        {
            // По контракту INotificationRepository.GetByUserIdAsync испорченный курсор — ArgumentException «cursor».
            return ScenarioResult<PageView<NotificationView>>.Fail(CoordinationErrorCodes.ValidationFailed);
        }

        var links = new LinkResolver(history, bookings, parkings, options.Value.ParkingId);
        var items = new List<NotificationView>(page.Items.Count);
        foreach (var notification in page.Items)
            items.Add(ToView(notification, await links.ResolveAsync(notification.HistoryId, ct)));

        return ScenarioResult<PageView<NotificationView>>.Ok(new PageView<NotificationView>(items, page.NextCursor));
    }

    /// <inheritdoc />
    public Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct) =>
        notifications.CountUnreadByUserIdAsync(userId, ct);

    /// <inheritdoc />
    public async Task<ScenarioResult<NotificationView>> GetAsync(Guid userId, Guid notificationId, CancellationToken ct)
    {
        var notification = await notifications.GetByIdAsync(notificationId, ct);
        if (notification is null || notification.UserId != userId)
            return ScenarioResult<NotificationView>.Fail(CoordinationErrorCodes.NotificationNotFound);

        var links = new LinkResolver(history, bookings, parkings, options.Value.ParkingId);
        return ScenarioResult<NotificationView>.Ok(ToView(notification, await links.ResolveAsync(notification.HistoryId, ct)));
    }

    /// <inheritdoc />
    public Task<ScenarioResult> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct) =>
        runner.RunAsync("notifications.mark-read", async (scope, token) =>
        {
            var notification = await notifications.GetByIdAsync(notificationId, token);
            if (notification is null || notification.UserId != userId)
                return ScenarioResult.Fail(CoordinationErrorCodes.NotificationNotFound);

            if (notification.IsRead())
                return ScenarioResult.Ok();

            notification.MarkRead(scope.Now);
            scope.AfterCommit(afterCommit => updates.PublishAsync(userId, notificationId, afterCommit));
            return ScenarioResult.Ok();
        }, ct);

    /// <inheritdoc />
    public Task<ScenarioResult> SubscribeAsync(Guid userId, PushSubscriptionCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(command.Endpoint)
            || string.IsNullOrWhiteSpace(command.P256dh)
            || string.IsNullOrWhiteSpace(command.Auth))
            return Task.FromResult(ScenarioResult.Fail(CoordinationErrorCodes.ValidationFailed));

        return runner.RunAsync("notifications.subscribe", async (scope, token) =>
        {
            await subscriptions.AttachAsync(userId, command, scope.Now, token);
            return ScenarioResult.Ok();
        }, ct);
    }

    /// <inheritdoc />
    public Task RevokeSubscriptionAsync(Guid userId, string endpoint, CancellationToken ct) =>
        runner.RunAsync("notifications.revoke-subscription", async (scope, token) =>
        {
            await subscriptions.RevokeOwnAsync(userId, endpoint, scope.Now, token);
            return ScenarioResult.Ok();
        }, ct);

    /// <inheritdoc />
    public Task<DueRunReport> ProcessDueRetriesAsync(CancellationToken ct) => delivery.ProcessDueRetriesAsync(ct);

    private static NotificationView ToView(Notification notification, NotificationLinks links) => new(
        notification.Id,
        notification.Type,
        notification.Status,
        notification.Title,
        notification.Body,
        notification.Reason,
        notification.CreatedAt,
        notification.ReadAt,
        links.BookingId,
        links.Spot);

    /// <summary>Бронь и место уведомления.</summary>
    private sealed record NotificationLinks(Guid? BookingId, SpotRefView? Spot)
    {
        public static readonly NotificationLinks None = new(null, null);
    }

    /// <summary>
    /// Ссылки уведомления на бронь и место — из деталей записи истории, через которую уведомление связано с исходом.
    /// У брони место показывается только назначенное: какое место держит бронь до прибытия, сотрудник не знает.
    /// Парковка читается один раз на ответ.
    /// </summary>
    private sealed class LinkResolver(
        IHistoryRepository history,
        IBookingRepository bookings,
        IParkingRepository parkings,
        Guid parkingId)
    {
        private Parking? _parking;

        public async Task<NotificationLinks> ResolveAsync(Guid? historyId, CancellationToken ct)
        {
            if (historyId is not { } id || await history.GetByIdAsync(id, ct) is not { } entry)
                return NotificationLinks.None;

            if (entry.BookingDetails is { } bookingDetails)
            {
                if (bookingDetails.BookingId is not { } bookingId)
                    return NotificationLinks.None;

                var booking = await bookings.GetByIdAsync(bookingId, ct);
                return new NotificationLinks(bookingId, await SpotAsync(booking?.AssignedSpotId, ct));
            }

            var spotId = entry.OccupancyDetails?.SpotId ?? entry.AdminDetails?.SpotId;
            return new NotificationLinks(null, await SpotAsync(spotId, ct));
        }

        private async Task<SpotRefView?> SpotAsync(Guid? spotId, CancellationToken ct)
        {
            if (spotId is not { } id)
                return null;

            _parking ??= await parkings.GetByIdAsync(parkingId, ct)
                ?? throw new InvalidOperationException($"Парковки MVP {parkingId} нет в БД.");
            foreach (var floor in _parking.Floors)
            {
                if (floor.Spots.FirstOrDefault(spot => spot.Id == id) is { } spot)
                    return new SpotRefView(spot.Id, spot.Number, floor.Id, floor.Number, spot.Status);
            }

            return null;
        }
    }
}
