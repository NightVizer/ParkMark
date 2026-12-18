using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Notifications;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Уведомления и push-подписки через настоящий координатор, каждый вызов — в своей области DI.</summary>
public static class TestNotificationActions
{
    /// <summary>Ключ p256dh, с которым устройства теста подписываются по умолчанию.</summary>
    public const string P256dh = "p256dh-key";

    /// <summary>Ключ auth, с которым устройства теста подписываются по умолчанию.</summary>
    public const string Auth = "auth-key";

    /// <summary>Подписывает устройство пользователя на push.</summary>
    public static Task<ScenarioResult> SubscribeAsync(
        this CoordinationTestHost host,
        Guid userId,
        string endpoint,
        string p256dh = P256dh,
        string auth = Auth) =>
        host.CallAsync<INotificationCoordinator, ScenarioResult>(notifications =>
            notifications.SubscribeAsync(userId, new PushSubscriptionCommand(endpoint, p256dh, auth), CancellationToken.None));

    /// <summary>Подписывает новое устройство пользователя на push и возвращает его адрес доставки.</summary>
    public static async Task<string> AddPushSubscriptionAsync(this CoordinationTestHost host, Guid userId)
    {
        var endpoint = NewEndpoint();
        var result = await host.SubscribeAsync(userId, endpoint);
        return result.Outcome == ScenarioOutcome.Succeeded
            ? endpoint
            : throw new InvalidOperationException($"Подписка в тесте отклонена: {result.Error?.Code}.");
    }

    /// <summary>Новый адрес доставки устройства.</summary>
    public static string NewEndpoint() => $"https://push.example/{Guid.NewGuid():N}";

    /// <summary>Отписывает устройство.</summary>
    public static Task RevokePushSubscriptionAsync(this CoordinationTestHost host, Guid userId, string endpoint) =>
        host.CallAsync<INotificationCoordinator>(
            notifications => notifications.RevokeSubscriptionAsync(userId, endpoint, CancellationToken.None));

    /// <summary>Страница уведомлений пользователя.</summary>
    public static Task<ScenarioResult<PageView<NotificationView>>> ListNotificationsAsync(
        this CoordinationTestHost host,
        Guid userId,
        string? cursor = null,
        int? limit = null) =>
        host.CallAsync<INotificationCoordinator, ScenarioResult<PageView<NotificationView>>>(
            notifications => notifications.ListAsync(userId, cursor, limit, CancellationToken.None));

    /// <summary>Все уведомления пользователя на первой странице; список должен открыться.</summary>
    public static async Task<IReadOnlyList<NotificationView>> NotificationsOfAsync(
        this CoordinationTestHost host,
        Guid userId)
    {
        var result = await host.ListNotificationsAsync(userId, limit: 100);
        return result.Data?.Items
            ?? throw new InvalidOperationException($"Список уведомлений в тесте отклонён: {result.Error?.Code}.");
    }

    /// <summary>Единственное уведомление пользователя.</summary>
    public static async Task<NotificationView> SingleNotificationOfAsync(this CoordinationTestHost host, Guid userId) =>
        Assert.Single(await host.NotificationsOfAsync(userId));

    /// <summary>Открывает уведомление.</summary>
    public static Task<ScenarioResult<NotificationView>> GetNotificationAsync(
        this CoordinationTestHost host,
        Guid userId,
        Guid notificationId) =>
        host.CallAsync<INotificationCoordinator, ScenarioResult<NotificationView>>(
            notifications => notifications.GetAsync(userId, notificationId, CancellationToken.None));

    /// <summary>Отмечает уведомление прочитанным.</summary>
    public static Task<ScenarioResult> MarkNotificationReadAsync(
        this CoordinationTestHost host,
        Guid userId,
        Guid notificationId) =>
        host.CallAsync<INotificationCoordinator, ScenarioResult>(
            notifications => notifications.MarkReadAsync(userId, notificationId, CancellationToken.None));

    /// <summary>Число непрочитанных уведомлений пользователя.</summary>
    public static Task<int> GetUnreadCountAsync(this CoordinationTestHost host, Guid userId) =>
        host.CallAsync<INotificationCoordinator, int>(
            notifications => notifications.GetUnreadCountAsync(userId, CancellationToken.None));

    /// <summary>Обрабатывает наступившие повторы доставки, как «Запуск по времени».</summary>
    public static Task<DueRunReport> ProcessDueRetriesAsync(this CoordinationTestHost host) =>
        host.CallAsync<INotificationCoordinator, DueRunReport>(
            notifications => notifications.ProcessDueRetriesAsync(CancellationToken.None));

    /// <summary>
    /// Даёт пользователю уведомление сценарием: бронь на новом месте, а через час — предложение продления. Время
    /// теста сдвигается на срок первого часа. Возвращает бронь.
    /// </summary>
    public static async Task<Guid> OfferExtensionAsync(this CoordinationTestHost host, Guid userId) =>
        (await host.OfferExtensionsAsync(userId))[0];

    /// <summary>
    /// Даёт каждому пользователю по предложению продления за один сдвиг времени на час: так прежние брони не успевают
    /// истечь. После сроков выполняет фоновую доставку и возвращает брони в порядке пользователей.
    /// </summary>
    public static async Task<IReadOnlyList<Guid>> OfferExtensionsAsync(this CoordinationTestHost host, params Guid[] userIds)
    {
        var bookings = new List<Guid>();
        foreach (var userId in userIds)
        {
            await host.AddSpotAsync();
            bookings.Add((await host.CreateAcceptedBookingAsync(userId)).Id);
        }

        host.SetTime(host.Time.GetUtcNow().AddHours(1));
        var report = await host.ProcessDueDeadlinesAsync();
        if (report.Handled != userIds.Length)
            throw new InvalidOperationException($"Предложения продления в тесте не сделаны: {report}.");
        await host.ProcessDueRetriesAsync();
        return bookings;
    }

    /// <summary>
    /// Кладёт уведомление, созданное в текущее время теста, через публичные репозитории — для видов и связей, которые
    /// сценарием ещё не создать. <paramref name="retryAt"/> — срок задания повтора доставки, если оно нужно.
    /// </summary>
    public static async Task<Guid> AddNotificationAsync(
        this CoordinationTestHost host,
        Guid userId,
        NotificationType type = NotificationType.SpotReleased,
        Guid? historyId = null,
        DateTimeOffset? retryAt = null,
        DateTimeOffset? createdAt = null)
    {
        var notification = new Notification(
            userId, type, "Тема", "Текст", $"test:{Guid.NewGuid():N}", createdAt ?? host.Time.GetUtcNow(), historyId);
        await host.SeedAsync(async services =>
        {
            await services.GetRequiredService<INotificationRepository>().AddAsync(notification);
            if (retryAt is { } at)
                await services.GetRequiredService<ISchedulerRepository>()
                    .AddAsync(ScheduledTrigger.ForNotificationRetry(notification.Id, at));
        });
        return notification.Id;
    }

    /// <summary>Кладёт ещё одно задание повтора доставки уведомления через публичный репозиторий.</summary>
    public static Task AddNotificationRetryAsync(this CoordinationTestHost host, Guid notificationId, DateTimeOffset at) =>
        host.SeedAsync(services => services.GetRequiredService<ISchedulerRepository>()
            .AddAsync(ScheduledTrigger.ForNotificationRetry(notificationId, at)));

    /// <summary>
    /// Кладёт запись истории о назначении брони при прибытии через публичный репозиторий: «Я приехал» появится в
    /// тикете 06. Возвращает запись.
    /// </summary>
    public static async Task<Guid> AddBookingAssignedHistoryAsync(this CoordinationTestHost host, Guid bookingId)
    {
        var historyId = Guid.NewGuid();
        await host.SeedAsync(services => services.GetRequiredService<IHistoryRepository>().AddAsync(new HistoryEntry(
            historyId,
            host.ParkingId,
            HistoryActionType.BookingAssigned,
            HistoryStatus.Succeeded,
            host.Time.GetUtcNow(),
            bookingDetails: new BookingHistoryDetails(
                historyId, bookingId, BookingStatus.Active, BookingStatus.Assigned))));
        return historyId;
    }

    /// <summary>
    /// Кладёт запись истории о действии администратора над местом через публичный репозиторий — для записей с
    /// заданными полями, например у вопроса, положенного в обход сценария. Возвращает запись.
    /// </summary>
    public static async Task<Guid> AddAdminHistoryAsync(this CoordinationTestHost host, Guid spotId, Guid affectedUserId)
    {
        var historyId = Guid.NewGuid();
        await host.SeedAsync(services => services.GetRequiredService<IHistoryRepository>().AddAsync(new HistoryEntry(
            historyId,
            host.ParkingId,
            HistoryActionType.AdminCorrection,
            HistoryStatus.Succeeded,
            host.Time.GetUtcNow(),
            adminDetails: new AdminActionHistoryDetails(
                historyId, spotId, SpotStatus.Occupied, SpotStatus.Free, affectedUserId, "Причина"))));
        return historyId;
    }
}
