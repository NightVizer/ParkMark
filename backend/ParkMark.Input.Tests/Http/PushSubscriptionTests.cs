using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ParkMark.Coordination;
using ParkMark.Coordination.Bookings;
using ParkMark.ExternalChannels.Push;
using ParkMark.Input.Hosting.TemporaryChannels;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Push-подписка устройства через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class PushSubscriptionTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string SubscriptionPath = "/api/v1/push/subscription";
    private const string RevokePath = "/api/v1/push/subscription/revoke";
    private const string Endpoint = "https://push.example.test/device-1";

    private static readonly object Subscription = new { endpoint = Endpoint, p256dh = "device-key", auth = "device-auth" };

    /// <summary>Срок первого часа брони, созданной в начале теста.</summary>
    private static readonly DateTimeOffset FirstDeadline = InputTestApplication.StartTime.AddHours(1);

    private InputTestApplication? _app;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public Task InitializeAsync() => Task.CompletedTask;

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Подписка — <c>204</c>; повтор с тем же адресом — тоже <c>204</c>. Push о новом уведомлении уходит один раз на
    /// подписанное устройство с его ключами и ID уведомления из списка.
    /// </summary>
    [Fact]
    public async Task SubscribedDeviceReceivesPushAboutNewNotification()
    {
        await StartAsync();
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP001");
        var token = auth.AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, SubscriptionPath, token, Subscription);
        using var repeated = await client.SendWithTokenAsync(HttpMethod.Put, SubscriptionPath, token, Subscription);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);
        token = await OfferExtensionAsync(client, token);
        var push = Assert.Single(App.Pushes.Pushes);
        Assert.Equal(auth.UserId(), push.UserId);
        Assert.Equal(Endpoint, push.Endpoint);
        Assert.Equal("device-key", push.P256dh);
        Assert.Equal("device-auth", push.Auth);
        var listed = await SingleNotificationIdAsync(client, token);
        Assert.Equal(listed, push.Message.NotificationId);
    }

    /// <summary>Отписка — <c>204</c>: push на отписанное устройство больше не уходит, уведомление всё равно в списке.</summary>
    [Fact]
    public async Task RevokedDeviceReceivesNoPush()
    {
        await StartAsync();
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        using (var subscribed = await client.SendWithTokenAsync(HttpMethod.Put, SubscriptionPath, token, Subscription))
            Assert.Equal(HttpStatusCode.NoContent, subscribed.StatusCode);

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, RevokePath, token, new { endpoint = Endpoint });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
        token = await OfferExtensionAsync(client, token);
        Assert.Empty(App.Pushes.Pushes);
        await SingleNotificationIdAsync(client, token);
    }

    /// <summary>Отписка неизвестного устройства — тоже <c>204</c>.</summary>
    [Fact]
    public async Task RevokeOfUnknownDeviceIsNoContent()
    {
        await StartAsync();
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Post, RevokePath, token, new { endpoint = "https://push.example.test/unknown" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>Пустой адрес доставки — <c>400 validation_failed</c>.</summary>
    [Fact]
    public async Task EmptyEndpointIsValidationFailed()
    {
        await StartAsync();
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Put, SubscriptionPath, token, new { endpoint = "", p256dh = "device-key", auth = "device-auth" });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
    }

    /// <summary>Подписка без access-токена — <c>401 unauthenticated</c>.</summary>
    [Fact]
    public async Task SubscribeWithoutTokenIsUnauthenticated()
    {
        await StartAsync();
        using var client = App.CreateClient();

        using var response = await client.PutAsync(SubscriptionPath, content: null);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    /// <summary>
    /// Временный канал push: уведомление на подписанное устройство не доставляется, но видно в списке и в счётчике.
    /// В журнале — событие <c>push.stub</c> с ID уведомления, без адреса доставки и ключей.
    /// </summary>
    [Fact]
    public async Task TemporaryChannelKeepsNotificationVisibleAndLogsWithoutDeviceData()
    {
        await StartAsync(services => services.Replace(ServiceDescriptor.Singleton<IWebPushSender, LoggingWebPushSender>()));
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        using (var subscribed = await client.SendWithTokenAsync(HttpMethod.Put, SubscriptionPath, token, Subscription))
            Assert.Equal(HttpStatusCode.NoContent, subscribed.StatusCode);

        token = await OfferExtensionAsync(client, token);

        var id = await SingleNotificationIdAsync(client, token);
        var stub = Assert.Single(App.Log.WithCode("push.stub"));
        Assert.Equal(id.ToString(), stub.Property("NotificationId"));
        Assert.DoesNotContain(Endpoint, stub.Everything);
        Assert.DoesNotContain("device-key", stub.Everything);
        Assert.DoesNotContain("device-auth", stub.Everything);
        Assert.Empty(App.Pushes.Pushes);
        using var count = await client.SendWithTokenAsync(HttpMethod.Get, NotificationTests.UnreadCountPath, token);
        Assert.Equal(1, (await count.ReadJsonAsync(HttpStatusCode.OK))["unreadCount"]!.GetValue<int>());
    }

    private async Task StartAsync(Action<IServiceCollection>? configure = null)
    {
        _app = await InputTestApplication.StartAsync(database, configure);
        await _app.AddFloorAsync("1", new ParkingSpot("1-1"));
    }

    /// <summary>
    /// Бронирует место и наступает срок первого часа: сотрудник получает уведомление о предложении продления.
    /// Возвращает свежий access-токен (прежний истёк за час).
    /// </summary>
    private async Task<string> OfferExtensionAsync(HttpClient client, string token)
    {
        using var created = await client.SendWithTokenAsync(HttpMethod.Post, BookingTests.BookingsPath, token);
        await created.ReadJsonAsync(HttpStatusCode.Created);
        App.Time.SetUtcNow(FirstDeadline);
        await App.CallAsync<IBookingCoordinator, DueRunReport>(
            bookings => bookings.ProcessDueDeadlinesAsync(CancellationToken.None));
        return (await client.LoginAsync("EMP001")).AccessToken();
    }

    private static async Task<Guid> SingleNotificationIdAsync(HttpClient client, string token)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, NotificationTests.NotificationsPath, token);
        var notification = Assert.Single((await response.ReadJsonAsync(HttpStatusCode.OK))["items"]!.AsArray())!;
        return Guid.Parse(notification["id"]!.GetValue<string>());
    }
}
