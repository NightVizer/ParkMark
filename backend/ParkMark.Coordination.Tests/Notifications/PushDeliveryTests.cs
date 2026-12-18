using Microsoft.Extensions.Logging;
using ParkMark.Coordination.Bookings;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.ExternalChannels.Push;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Notifications;

/// <summary>
/// Проверяет доставку push по уведомлениям и её повторы через <see cref="INotificationCoordinator"/>: первая отправка
/// уходит после фиксации сценария, неудача повторяется через 5 с, 15 с, 30 с, 60 с и 3 мин, шестая неудача делает
/// уведомление недоставленным.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class PushDeliveryTests(PostgresDatabase database) : IAsyncLifetime
{
    /// <summary>Паузы перед повторами после неудач 1–5.</summary>
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromSeconds(60),
        TimeSpan.FromMinutes(3)
    ];

    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>
    /// Проверяет, что доставки хотя бы на одно устройство хватает: уведомление отправлено и больше не повторяется,
    /// хотя на другое устройство отправка не удалась.
    /// </summary>
    [Fact]
    public async Task DeliveryToAtLeastOneDeviceMarksNotificationSent()
    {
        var user = await _host.RegisterAsync("EMP001");
        var failing = await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddPushSubscriptionAsync(user.Id);
        _host.Pushes.Respond = push => push.Endpoint == failing ? PushDeliveryResult.Failed : PushDeliveryResult.Delivered;

        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(2, _host.Pushes.Pushes.Count);
        Assert.Equal(NotificationStatus.Sent, (await _host.SingleNotificationOfAsync(user.Id)).Status);
        _host.SetTime(_host.Time.GetUtcNow().AddHours(1));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueRetriesAsync());
        Assert.Equal(2, _host.Pushes.Pushes.Count);
    }

    /// <summary>
    /// Проверяет повторы неудачной доставки: каждый ровно в свой срок — через 5 с, 15 с, 30 с, 60 с и 3 мин после
    /// прежней попытки; после шестой неудачи уведомление недоставленное, остаётся в списке и больше не отправляется.
    /// </summary>
    [Fact]
    public async Task FailedDeliveryIsRetriedOnScheduleThenBecomesUndelivered()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        _host.Pushes.Respond = _ => PushDeliveryResult.Failed;
        await _host.OfferExtensionAsync(user.Id);
        Assert.Single(_host.Pushes.Pushes);

        foreach (var delay in RetryDelays)
        {
            var attemptAt = _host.Time.GetUtcNow();
            Assert.Equal(NotificationStatus.Pending, (await _host.SingleNotificationOfAsync(user.Id)).Status);
            _host.SetTime(attemptAt + delay - TimeSpan.FromMilliseconds(1));
            Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueRetriesAsync());

            _host.SetTime(attemptAt + delay);
            Assert.Equal(new DueRunReport(1, 0, 0), await _host.ProcessDueRetriesAsync());
        }

        Assert.Equal(6, _host.Pushes.Pushes.Count);
        Assert.Equal(NotificationStatus.Undelivered, (await _host.SingleNotificationOfAsync(user.Id)).Status);
        _host.SetTime(_host.Time.GetUtcNow().AddHours(1));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueRetriesAsync());
        Assert.Equal(6, _host.Pushes.Pushes.Count);
    }

    /// <summary>
    /// Проверяет, что уведомление без подписок проходит те же повторы, особого случая нет: сотрудник, подписавшийся в
    /// эти секунды, получает его при повторе.
    /// </summary>
    [Fact]
    public async Task NotificationWithoutSubscriptionsReachesDeviceSubscribedBeforeRetry()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.OfferExtensionAsync(user.Id);
        Assert.Empty(_host.Pushes.Pushes);
        Assert.Equal(NotificationStatus.Pending, (await _host.SingleNotificationOfAsync(user.Id)).Status);
        var endpoint = await _host.AddPushSubscriptionAsync(user.Id);

        _host.SetTime(_host.Time.GetUtcNow() + RetryDelays[0]);
        var report = await _host.ProcessDueRetriesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        Assert.Equal(endpoint, Assert.Single(_host.Pushes.Pushes).Endpoint);
        Assert.Equal(NotificationStatus.Sent, (await _host.SingleNotificationOfAsync(user.Id)).Status);
    }

    /// <summary>Проверяет, что без подписок уведомление после шестой неудачи тоже становится недоставленным.</summary>
    [Fact]
    public async Task NotificationWithoutSubscriptionsBecomesUndeliveredAfterSixAttempts()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.OfferExtensionAsync(user.Id);

        foreach (var delay in RetryDelays)
        {
            _host.SetTime(_host.Time.GetUtcNow() + delay);
            Assert.Equal(new DueRunReport(1, 0, 0), await _host.ProcessDueRetriesAsync());
        }

        Assert.Equal(NotificationStatus.Undelivered, (await _host.SingleNotificationOfAsync(user.Id)).Status);
        Assert.Empty(_host.Pushes.Pushes);
    }

    /// <summary>
    /// Проверяет доставку «не реже одного раза» для первой отправки: запрос отменили сразу после фиксации, пока push
    /// уходил, и итог первой попытки не записан. Уведомление не теряется: через 5 с его доставляет повтор.
    /// </summary>
    [Fact]
    public async Task LostFirstAttemptIsRetried()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(_host.Time.GetUtcNow().AddHours(1));
        using var request = new CancellationTokenSource();
        _host.Pushes.OnSend = async _ =>
        {
            _host.Pushes.OnSend = null;
            await request.CancelAsync();
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _host.CallAsync<IBookingCoordinator, DueRunReport>(bookings => bookings.ProcessDueDeadlinesAsync(request.Token)));

        Assert.True((await _host.GetCurrentBookingAsync(user.Id))!.ExtensionOffered);
        Assert.Equal(NotificationStatus.Pending, (await _host.SingleNotificationOfAsync(user.Id)).Status);
        _host.SetTime(_host.Time.GetUtcNow() + RetryDelays[0]);
        Assert.Equal(new DueRunReport(1, 0, 0), await _host.ProcessDueRetriesAsync());
        Assert.Equal(2, _host.Pushes.Pushes.Count);
        Assert.Equal(NotificationStatus.Sent, (await _host.SingleNotificationOfAsync(user.Id)).Status);
    }

    /// <summary>
    /// Проверяет, что подписка, которую канал назвал недействительной, отзывается: повтор на неё уже не уходит, а
    /// попытка без доставки считается неудачной.
    /// </summary>
    [Fact]
    public async Task SubscriptionReportedInvalidIsRevoked()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        _host.Pushes.Respond = _ => PushDeliveryResult.SubscriptionInvalid;
        await _host.OfferExtensionAsync(user.Id);

        _host.SetTime(_host.Time.GetUtcNow() + RetryDelays[0]);
        var report = await _host.ProcessDueRetriesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        Assert.Single(_host.Pushes.Pushes);
        Assert.Equal(NotificationStatus.Pending, (await _host.SingleNotificationOfAsync(user.Id)).Status);
    }

    /// <summary>
    /// Проверяет, что сбой канала не отменяет сохранённого сценария: предложение продления сохранено, сбой в журнале,
    /// попытка считается неудачной и повторяется.
    /// </summary>
    [Fact]
    public async Task ChannelFailureKeepsScenarioAndIsRetried()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        _host.Pushes.Respond = _ => throw new HttpRequestException("канал недоступен");

        await _host.OfferExtensionAsync(user.Id);

        Assert.True((await _host.GetCurrentBookingAsync(user.Id))!.ExtensionOffered);
        Assert.Equal(NotificationStatus.Pending, (await _host.SingleNotificationOfAsync(user.Id)).Status);
        Assert.Contains(_host.Log.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("Push", StringComparison.Ordinal));
        _host.Pushes.Respond = null;
        _host.SetTime(_host.Time.GetUtcNow() + RetryDelays[0]);
        Assert.Equal(new DueRunReport(1, 0, 0), await _host.ProcessDueRetriesAsync());
        Assert.Equal(2, _host.Pushes.Pushes.Count);
        Assert.Equal(NotificationStatus.Sent, (await _host.SingleNotificationOfAsync(user.Id)).Status);
    }

    /// <summary>
    /// Проверяет пачку повторов: наступившие повторы разных уведомлений обрабатываются одним вызовом, каждый со своим
    /// исходом — сбой одного не мешает доставке другого.
    /// </summary>
    [Fact]
    public async Task DueRetriesAreProcessedAsBatchEachWithItsOwnOutcome()
    {
        var first = await _host.RegisterAsync("EMP001");
        var second = await _host.RegisterAsync("EMP002");
        await _host.AddPushSubscriptionAsync(first.Id);
        await _host.AddPushSubscriptionAsync(second.Id);
        var at = _host.Time.GetUtcNow();
        await _host.AddNotificationAsync(first.Id, retryAt: at);
        await _host.AddNotificationAsync(second.Id, retryAt: at);
        _host.Pushes.Respond = push => push.UserId == first.Id
            ? throw new HttpRequestException("канал недоступен")
            : PushDeliveryResult.Delivered;

        var report = await _host.ProcessDueRetriesAsync();

        Assert.Equal(new DueRunReport(2, 0, 0), report);
        Assert.Equal(NotificationStatus.Pending, (await _host.SingleNotificationOfAsync(first.Id)).Status);
        Assert.Equal(NotificationStatus.Sent, (await _host.SingleNotificationOfAsync(second.Id)).Status);
    }

    /// <summary>
    /// Проверяет, что push открывает нужный экран по виду уведомления: продление брони, ответ на вопрос администратора,
    /// ночную проверку; остальные — список уведомлений.
    /// </summary>
    [Theory]
    [InlineData(NotificationType.BookingExtensionOffered, "/extend")]
    [InlineData(NotificationType.MoveRequested, "/move-answer")]
    [InlineData(NotificationType.NightConfirmationRequested, "/night-check")]
    [InlineData(NotificationType.SpotReleased, "/notifications")]
    public async Task PushOpensScreenByNotificationType(NotificationType type, string url)
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var notificationId = await _host.AddNotificationAsync(user.Id, type, retryAt: _host.Time.GetUtcNow());

        await _host.ProcessDueRetriesAsync();

        var message = Assert.Single(_host.Pushes.Pushes).Message;
        Assert.Equal(notificationId, message.NotificationId);
        Assert.Equal(type, message.Type);
        Assert.Equal(url, message.Url);
    }

    /// <summary>
    /// Проверяет, что отправленное уведомление не повторяется: оставшееся задание повтора только помечается
    /// обработанным, push не уходит.
    /// </summary>
    [Fact]
    public async Task SentNotificationIsNotRetried()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var at = _host.Time.GetUtcNow();
        var notificationId = await _host.AddNotificationAsync(user.Id, retryAt: at);
        await _host.AddNotificationRetryAsync(notificationId, at.AddMinutes(1));
        Assert.Equal(new DueRunReport(1, 0, 0), await _host.ProcessDueRetriesAsync());

        _host.SetTime(at.AddMinutes(1));
        var report = await _host.ProcessDueRetriesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        Assert.Single(_host.Pushes.Pushes);
        Assert.Equal(NotificationStatus.Sent, (await _host.SingleNotificationOfAsync(user.Id)).Status);
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueRetriesAsync());
    }

    /// <summary>
    /// Проверяет, что устаревшая попытка доставки не регистрируется как неудача: пока одна попытка шла, тот же повтор
    /// выполнила другая и записала свой исход. Вторая попытка пропускается, поэтому неудач до недоставленного всё так
    /// же шесть, а push — на один больше.
    /// </summary>
    [Fact]
    public async Task StaleDeliveryAttemptIsNotRegisteredAsFailure()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        _host.Pushes.Respond = _ => PushDeliveryResult.Failed;
        await _host.OfferExtensionAsync(user.Id);
        _host.SetTime(_host.Time.GetUtcNow() + RetryDelays[0]);
        DueRunReport? concurrent = null;
        _host.Pushes.OnSend = async _ =>
        {
            _host.Pushes.OnSend = null;
            concurrent = await _host.ProcessDueRetriesAsync();
        };

        var stale = await _host.ProcessDueRetriesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), concurrent);
        Assert.Equal(new DueRunReport(0, 1, 0), stale);
        for (var i = 0; i < 10; i++)
        {
            _host.SetTime(_host.Time.GetUtcNow().AddMinutes(10));
            await _host.ProcessDueRetriesAsync();
        }

        Assert.Equal(7, _host.Pushes.Pushes.Count);
        Assert.Equal(NotificationStatus.Undelivered, (await _host.SingleNotificationOfAsync(user.Id)).Status);
    }

    /// <summary>
    /// Проверяет (Р6 п.2), что push, ушедший на подписку, которая во время отправки перешла к другому сотруднику, не
    /// засчитывается доставленным: уведомление ждёт отправки, и через 5 с повтор доставляет его на новое устройство
    /// получателя.
    /// </summary>
    [Fact]
    public async Task PushToSubscriptionMovedToAnotherUserDuringSendIsRetried()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        var endpoint = await _host.AddPushSubscriptionAsync(user.Id);
        SubscribeDuringFirstSend(other.Id, endpoint, auth: "other-auth");

        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(NotificationStatus.Pending, (await _host.SingleNotificationOfAsync(user.Id)).Status);
        var newDevice = await _host.AddPushSubscriptionAsync(user.Id);
        _host.SetTime(_host.Time.GetUtcNow() + RetryDelays[0]);
        Assert.Equal(new DueRunReport(1, 0, 0), await _host.ProcessDueRetriesAsync());
        Assert.Equal(new[] { endpoint, newDevice }, _host.Pushes.Pushes.Select(push => push.Endpoint));
        Assert.Equal(NotificationStatus.Sent, (await _host.SingleNotificationOfAsync(user.Id)).Status);
    }

    /// <summary>
    /// Проверяет (Р6 п.2), что push не засчитывается доставленным, если за время отправки у подписки получателя
    /// сменился ключ auth: устройство не расшифрует push со старыми ключами, и через 5 с повтор уходит с новыми.
    /// </summary>
    [Fact]
    public async Task PushSentWithReplacedAuthIsRetriedWithNewKeys()
    {
        var user = await _host.RegisterAsync("EMP001");
        var endpoint = await _host.AddPushSubscriptionAsync(user.Id);
        SubscribeDuringFirstSend(user.Id, endpoint, auth: "new-auth");

        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(NotificationStatus.Pending, (await _host.SingleNotificationOfAsync(user.Id)).Status);
        _host.SetTime(_host.Time.GetUtcNow() + RetryDelays[0]);
        Assert.Equal(new DueRunReport(1, 0, 0), await _host.ProcessDueRetriesAsync());
        Assert.Equal(new[] { TestNotificationActions.Auth, "new-auth" }, _host.Pushes.Pushes.Select(push => push.Auth));
        Assert.Equal(NotificationStatus.Sent, (await _host.SingleNotificationOfAsync(user.Id)).Status);
    }

    /// <summary>
    /// Проверяет (Р6 п.2), что повторная подписка того же устройства тем же владельцем с прежним ключом auth во время
    /// отправки доставку не отменяет: уведомление отправлено, как раньше.
    /// </summary>
    [Fact]
    public async Task PushToSameOwnerWithSameAuthStaysDelivered()
    {
        var user = await _host.RegisterAsync("EMP001");
        var endpoint = await _host.AddPushSubscriptionAsync(user.Id);
        SubscribeDuringFirstSend(user.Id, endpoint, TestNotificationActions.Auth);

        await _host.OfferExtensionAsync(user.Id);

        Assert.Single(_host.Pushes.Pushes);
        Assert.Equal(NotificationStatus.Sent, (await _host.SingleNotificationOfAsync(user.Id)).Status);
    }

    /// <summary>
    /// Проверяет (перенесено из тикета 01), что доставка после фиксации открывает свой сценарий в той же области DI и
    /// видит текущее состояние БД, а не прочитанное прежним сценарием: уведомление, прочитанное, пока шла отправка,
    /// после доставки прочитанное, а не просто отправленное.
    /// </summary>
    [Fact]
    public async Task DeliveryAfterCommitSeesCurrentDatabaseState()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        _host.Pushes.OnSend = async push =>
        {
            _host.Pushes.OnSend = null;
            await _host.MarkNotificationReadAsync(user.Id, push.Message.NotificationId);
        };

        await _host.OfferExtensionAsync(user.Id);

        var notification = await _host.SingleNotificationOfAsync(user.Id);
        Assert.NotNull(notification.ReadAt);
        Assert.Equal(NotificationStatus.Read, notification.Status);
    }

    /// <summary>
    /// Пока уходит первый push, подписывает устройство <paramref name="endpoint"/> на пользователя
    /// <paramref name="userId"/> с ключом <paramref name="auth"/>: адрес доставки меняет владельца или ключи во время
    /// отправки.
    /// </summary>
    private void SubscribeDuringFirstSend(Guid userId, string endpoint, string auth) =>
        _host.Pushes.OnSend = async _ =>
        {
            _host.Pushes.OnSend = null;
            Assert.Equal(ScenarioOutcome.Succeeded, (await _host.SubscribeAsync(userId, endpoint, auth: auth)).Outcome);
        };
}
