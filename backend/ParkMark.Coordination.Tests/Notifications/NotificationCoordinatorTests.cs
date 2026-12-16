using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Notifications;

/// <summary>
/// Проверяет уведомления сотрудника через <see cref="INotificationCoordinator"/>: список, число непрочитанных,
/// открытие, прочтение, подписку и отписку устройства. Доставка push и её повторы — <see cref="PushDeliveryTests"/>.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed partial class NotificationCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>
    /// Проверяет, что в списке только свои уведомления, новые первыми, со ссылкой на бронь; место скрытого закрепления
    /// не показывается.
    /// </summary>
    [Fact]
    public async Task ListShowsOwnNotificationsNewestFirstWithBookingLink()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var bookingId = await _host.OfferExtensionAsync(user.Id);
        var offeredAt = _host.Time.GetUtcNow();
        _host.SetTime(offeredAt.AddMinutes(10));
        await _host.ProcessDueDeadlinesAsync();

        var result = await _host.ListNotificationsAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Data!.NextCursor);
        Assert.Equal(
            [NotificationType.BookingEnded, NotificationType.BookingExtensionOffered],
            result.Data.Items.Select(n => n.Type));
        Assert.All(result.Data.Items, n =>
        {
            Assert.Equal(bookingId, n.BookingId);
            Assert.Null(n.Spot);
            Assert.Null(n.ReadAt);
            Assert.False(string.IsNullOrWhiteSpace(n.Title));
            Assert.False(string.IsNullOrWhiteSpace(n.Body));
        });
        Assert.Equal(offeredAt, result.Data.Items[1].CreatedAt);
        Assert.Empty(await _host.NotificationsOfAsync(other.Id));
    }

    /// <summary>Проверяет ссылку уведомления на место: номер, этаж и текущий статус места.</summary>
    [Fact]
    public async Task NotificationAboutSpotLinksToSpotWithFloor()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var historyId = await _host.AddAdminHistoryAsync(spotId, user.Id);
        await _host.AddNotificationAsync(user.Id, NotificationType.SpotReleased, historyId);

        var notification = await _host.SingleNotificationOfAsync(user.Id);

        Assert.Null(notification.BookingId);
        Assert.NotNull(notification.Spot);
        Assert.Equal(spotId, notification.Spot.SpotId);
        Assert.Equal("1-1", notification.Spot.Number);
        Assert.Equal("1", notification.Spot.FloorNumber);
        Assert.Equal(SpotStatus.Free, notification.Spot.Status);
    }

    /// <summary>
    /// Проверяет ссылку уведомления о брони, назначенной при прибытии: бронь и её назначенное место.
    /// </summary>
    [Fact]
    public async Task NotificationAboutAssignedBookingLinksToAssignedSpot()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var bookingId = await _host.AddBookingAsync(user.Id, b => b.AssignOnArrival(spotId, _host.Time.GetUtcNow()));
        var historyId = await _host.AddBookingAssignedHistoryAsync(bookingId);
        await _host.AddNotificationAsync(user.Id, NotificationType.BookingReminder, historyId);

        var notification = await _host.SingleNotificationOfAsync(user.Id);

        Assert.Equal(bookingId, notification.BookingId);
        Assert.Equal(spotId, notification.Spot?.SpotId);
        Assert.Equal("1-1", notification.Spot!.Number);
    }

    /// <summary>Проверяет страницы: по умолчанию 20 уведомлений, следующая страница продолжает без повторов.</summary>
    [Fact]
    public async Task ListPagesByTwentyByDefault()
    {
        var user = await _host.RegisterAsync("EMP001");
        for (var i = 0; i < 25; i++)
            await _host.AddNotificationAsync(user.Id, createdAt: CoordinationTestHost.StartTime.AddMinutes(i));

        var first = (await _host.ListNotificationsAsync(user.Id)).Data!;
        var second = (await _host.ListNotificationsAsync(user.Id, first.NextCursor)).Data!;

        Assert.Equal(20, first.Items.Count);
        Assert.NotNull(first.NextCursor);
        Assert.Equal(CoordinationTestHost.StartTime.AddMinutes(24), first.Items[0].CreatedAt);
        Assert.Equal(5, second.Items.Count);
        Assert.Null(second.NextCursor);
        Assert.Equal(25, first.Items.Concat(second.Items).Select(n => n.Id).Distinct().Count());
    }

    /// <summary>Проверяет, что страница больше 100 урезается до 100.</summary>
    [Fact]
    public async Task PageLargerThanHundredIsCutToHundred()
    {
        var user = await _host.RegisterAsync("EMP001");
        for (var i = 0; i < 101; i++)
            await _host.AddNotificationAsync(user.Id, createdAt: CoordinationTestHost.StartTime.AddSeconds(i));

        var page = (await _host.ListNotificationsAsync(user.Id, limit: 500)).Data!;

        Assert.Equal(100, page.Items.Count);
        Assert.NotNull(page.NextCursor);
    }

    /// <summary>Проверяет, что размер страницы меньше 1 и испорченный курсор дают validation_failed.</summary>
    [Theory]
    [InlineData(null, 0)]
    [InlineData("not-a-cursor", null)]
    public async Task InvalidPageRequestIsRejected(string? cursor, int? limit)
    {
        var user = await _host.RegisterAsync("EMP001");

        var result = await _host.ListNotificationsAsync(user.Id, cursor, limit);

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, result.Error?.Code);
    }

    /// <summary>Проверяет число непрочитанных: только свои, прочитанное не считается.</summary>
    [Fact]
    public async Task UnreadCountCountsOnlyOwnUnreadNotifications()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var first = await _host.AddNotificationAsync(user.Id);
        await _host.AddNotificationAsync(user.Id);
        await _host.AddNotificationAsync(other.Id);

        Assert.Equal(2, await _host.GetUnreadCountAsync(user.Id));
        await _host.MarkNotificationReadAsync(user.Id, first);

        Assert.Equal(1, await _host.GetUnreadCountAsync(user.Id));
        Assert.Equal(1, await _host.GetUnreadCountAsync(other.Id));
    }

    /// <summary>Проверяет, что своё уведомление открывается со ссылкой на бронь.</summary>
    [Fact]
    public async Task OwnNotificationOpens()
    {
        var user = await _host.RegisterAsync("EMP001");
        var bookingId = await _host.OfferExtensionAsync(user.Id);
        var listed = await _host.SingleNotificationOfAsync(user.Id);

        var result = await _host.GetNotificationAsync(user.Id, listed.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(listed, result.Data);
        Assert.Equal(bookingId, result.Data!.BookingId);
    }

    /// <summary>Проверяет, что чужое и неизвестное уведомление не открывается и не читается: notification_not_found.</summary>
    [Fact]
    public async Task ForeignOrUnknownNotificationIsNotFound()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var foreign = await _host.AddNotificationAsync(other.Id);

        Assert.Equal(CoordinationErrorCodes.NotificationNotFound, (await _host.GetNotificationAsync(user.Id, foreign)).Error?.Code);
        Assert.Equal(CoordinationErrorCodes.NotificationNotFound, (await _host.GetNotificationAsync(user.Id, Guid.NewGuid())).Error?.Code);
        Assert.Equal(CoordinationErrorCodes.NotificationNotFound, (await _host.MarkNotificationReadAsync(user.Id, foreign)).Error?.Code);
        Assert.Equal(CoordinationErrorCodes.NotificationNotFound, (await _host.MarkNotificationReadAsync(user.Id, Guid.NewGuid())).Error?.Code);
        Assert.Null((await _host.SingleNotificationOfAsync(other.Id)).ReadAt);
    }

    /// <summary>
    /// Проверяет прочтение: отправленное уведомление становится прочитанным со временем прочтения, повтор позже
    /// успешен и сохраняет первое время.
    /// </summary>
    [Fact]
    public async Task ReadingIsRepeatableAndKeepsFirstReadTime()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.OfferExtensionAsync(user.Id);
        var notification = await _host.SingleNotificationOfAsync(user.Id);
        Assert.Equal(NotificationStatus.Sent, notification.Status);
        var readAt = _host.Time.GetUtcNow().AddMinutes(1);
        _host.SetTime(readAt);

        var first = await _host.MarkNotificationReadAsync(user.Id, notification.Id);
        _host.SetTime(readAt.AddMinutes(5));
        var second = await _host.MarkNotificationReadAsync(user.Id, notification.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, first.Outcome);
        Assert.Equal(ScenarioOutcome.Succeeded, second.Outcome);
        var read = (await _host.GetNotificationAsync(user.Id, notification.Id)).Data!;
        Assert.Equal(readAt, read.ReadAt);
        Assert.Equal(NotificationStatus.Read, read.Status);
    }
}
