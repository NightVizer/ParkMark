using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using ParkMark.Coordination;
using ParkMark.Coordination.Notifications;
using ParkMark.DataAccess.Interfaces;
using ParkMark.ExternalChannels.Push;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;
using static ParkMark.Input.Tests.Infrastructure.TestNotifications;

namespace ParkMark.Input.Tests.Http;

/// <summary>Push-подписка устройства через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class PushSubscriptionTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string SubscriptionPath = "/api/v1/push/subscription";
    private const string RevokePath = "/api/v1/push/subscription/revoke";
    private const string Endpoint = "https://fcm.googleapis.com/fcm/send/device-1";

    private static readonly string DeviceKey = CreateDeviceKey();
    private static readonly string DeviceAuth = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16));
    private static readonly object Subscription = new { endpoint = Endpoint, p256dh = DeviceKey, auth = DeviceAuth };

    [Fact]
    public async Task UnsupportedEndpointIsRejectedBeforeSavingSubscription()
    {
        await StartAsync();
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP001");
        using var response = await client.SendWithTokenAsync(HttpMethod.Put, SubscriptionPath, auth.AccessToken(),
            new { endpoint = "https://push.example.test/device", p256dh = DeviceKey, auth = DeviceAuth });

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Contains("endpoint", problem.Errors!.Keys);
        var active = await App.CallAsync<IPushSubscriptionRepository, IReadOnlyList<PushSubscription>>(
            repository => repository.GetActiveByUserIdAsync(auth.UserId()));
        Assert.Empty(active);
    }

    [Fact]
    public async Task InvalidEncryptionKeysAreReportedByField()
    {
        await StartAsync();
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP001");
        using var response = await client.SendWithTokenAsync(HttpMethod.Put, SubscriptionPath, auth.AccessToken(),
            new { endpoint = Endpoint, p256dh = "invalid-key", auth = "invalid-auth-secret" });

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(["auth", "p256dh"], problem.Errors!.Keys.Order().ToArray());
    }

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
        token = await OfferExtensionAsync(client, "EMP001", token);
        Assert.Empty(App.Pushes.Pushes);
        await DeliverDuePushesAsync();
        var push = Assert.Single(App.Pushes.Pushes);
        Assert.Equal(auth.UserId(), push.UserId);
        Assert.Equal(Endpoint, push.Endpoint);
        Assert.Equal(DeviceKey, push.P256dh);
        Assert.Equal(DeviceAuth, push.Auth);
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
        token = await OfferExtensionAsync(client, "EMP001", token);
        await DeliverDuePushesAsync();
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
    /// При неудачной доставке push уведомление остаётся в списке и в счётчике.
    /// </summary>
    [Fact]
    public async Task FailedPushDeliveryKeepsNotificationVisible()
    {
        await StartAsync();
        App.Pushes.Respond = _ => PushDeliveryResult.Failed;
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        using (var subscribed = await client.SendWithTokenAsync(HttpMethod.Put, SubscriptionPath, token, Subscription))
            Assert.Equal(HttpStatusCode.NoContent, subscribed.StatusCode);

        token = await OfferExtensionAsync(client, "EMP001", token);
        await DeliverDuePushesAsync();

        var id = await SingleNotificationIdAsync(client, token);
        Assert.Equal(id, Assert.Single(App.Pushes.Pushes).Message.NotificationId);
        Assert.Equal(1, await client.UnreadCountAsync(token));
    }

    private async Task StartAsync()
    {
        _app = await InputTestApplication.StartAsync(database);
        await _app.AddFloorAsync("1", new ParkingSpot("1-1"));
    }

    /// <summary>Доводит бронь сотрудника до предложения продления и возвращает свежий access-токен.</summary>
    private async Task<string> OfferExtensionAsync(HttpClient client, string employeeId, string token) =>
        (await App.OfferExtensionAsync(client, employeeId, token)).AccessToken;

    private static async Task<Guid> SingleNotificationIdAsync(HttpClient client, string token) =>
        Guid.Parse((await client.SingleNotificationAsync(token))["id"]!.GetValue<string>());

    private Task<DueRunReport> DeliverDuePushesAsync() =>
        App.CallAsync<INotificationCoordinator, DueRunReport>(
            notifications => notifications.ProcessDueRetriesAsync(CancellationToken.None));

    private static string CreateDeviceKey()
    {
        using var keys = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var point = keys.ExportParameters(false).Q;
        return WebEncoders.Base64UrlEncode([4, .. point.X!, .. point.Y!]);
    }
}
