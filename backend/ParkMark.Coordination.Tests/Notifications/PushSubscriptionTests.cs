using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Tests.Infrastructure;

namespace ParkMark.Coordination.Tests.Notifications;

/// <summary>
/// Проверяет push-подписку устройства через <see cref="INotificationCoordinator"/> и отписку при выходе через
/// <see cref="ISessionCoordinator"/>. Куда ушёл push, видно по отправке push после уведомления.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class PushSubscriptionTests(PostgresDatabase database) : IAsyncLifetime
{
    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>Проверяет, что новый адрес доставки становится подпиской: push уходит на него с ключами устройства.</summary>
    [Fact]
    public async Task NewEndpointBecomesSubscription()
    {
        var user = await _host.RegisterAsync("EMP001");
        var endpoint = TestNotificationActions.NewEndpoint();

        var result = await _host.SubscribeAsync(user.Id, endpoint, "key-1", "auth-1");
        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var push = Assert.Single(_host.Pushes.Pushes);
        Assert.Equal((user.Id, endpoint, "key-1", "auth-1"), (push.UserId!.Value, push.Endpoint, push.P256dh, push.Auth));
    }

    /// <summary>Проверяет, что повторная подписка своего активного устройства ничего не меняет: push уходит один.</summary>
    [Fact]
    public async Task RepeatedOwnSubscriptionChangesNothing()
    {
        var user = await _host.RegisterAsync("EMP001");
        var endpoint = await _host.AddPushSubscriptionAsync(user.Id);

        var result = await _host.SubscribeAsync(user.Id, endpoint);
        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(endpoint, Assert.Single(_host.Pushes.Pushes).Endpoint);
    }

    /// <summary>
    /// Проверяет, что адрес другого пользователя переходит к вошедшему с новыми ключами: push вошедшего уходит туда с
    /// новыми ключами, прежнему владельцу на этот адрес больше ничего не уходит.
    /// </summary>
    [Fact]
    public async Task EndpointOfAnotherUserMovesToSignedInUserWithNewKeys()
    {
        var previous = await _host.RegisterAsync("EMP001");
        var current = await _host.RegisterAsync("EMP002");
        var endpoint = TestNotificationActions.NewEndpoint();
        await _host.SubscribeAsync(previous.Id, endpoint, "old-key", "old-auth");

        var result = await _host.SubscribeAsync(current.Id, endpoint, "new-key", "new-auth");
        await _host.OfferExtensionsAsync(current.Id, previous.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var push = Assert.Single(_host.Pushes.Pushes);
        Assert.Equal((current.Id, endpoint, "new-key", "new-auth"), (push.UserId!.Value, push.Endpoint, push.P256dh, push.Auth));
    }

    /// <summary>Проверяет, что отозванная подписка при новой подписке оживает с новыми ключами.</summary>
    [Fact]
    public async Task RevokedSubscriptionIsAttachedAgainWithNewKeys()
    {
        var user = await _host.RegisterAsync("EMP001");
        var endpoint = await _host.AddPushSubscriptionAsync(user.Id);
        await _host.RevokePushSubscriptionAsync(user.Id, endpoint);

        var result = await _host.SubscribeAsync(user.Id, endpoint, "new-key", "new-auth");
        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var push = Assert.Single(_host.Pushes.Pushes);
        Assert.Equal((endpoint, "new-key", "new-auth"), (push.Endpoint, push.P256dh, push.Auth));
    }

    /// <summary>Проверяет, что пустой адрес доставки или ключ дают validation_failed.</summary>
    [Theory]
    [InlineData(" ", "key", "auth")]
    [InlineData("https://push.example/1", "", "auth")]
    [InlineData("https://push.example/1", "key", " ")]
    public async Task BlankEndpointOrKeyIsRejected(string endpoint, string p256dh, string auth)
    {
        var user = await _host.RegisterAsync("EMP001");

        var result = await _host.SubscribeAsync(user.Id, endpoint, p256dh, auth);

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, result.Error?.Code);
    }

    /// <summary>Проверяет, что отписка снимает своё устройство: push туда больше не уходит.</summary>
    [Fact]
    public async Task RevokingOwnSubscriptionStopsPushes()
    {
        var user = await _host.RegisterAsync("EMP001");
        var endpoint = await _host.AddPushSubscriptionAsync(user.Id);

        await _host.RevokePushSubscriptionAsync(user.Id, endpoint);
        await _host.OfferExtensionAsync(user.Id);

        Assert.Empty(_host.Pushes.Pushes);
    }

    /// <summary>Проверяет, что чужую подписку отписать нельзя, а неизвестный адрес просто пропускается.</summary>
    [Fact]
    public async Task RevokingForeignOrUnknownSubscriptionLeavesItActive()
    {
        var user = await _host.RegisterAsync("EMP001");
        var owner = await _host.RegisterAsync("EMP002");
        var endpoint = await _host.AddPushSubscriptionAsync(owner.Id);

        await _host.RevokePushSubscriptionAsync(user.Id, endpoint);
        await _host.RevokePushSubscriptionAsync(user.Id, TestNotificationActions.NewEndpoint());
        await _host.OfferExtensionAsync(owner.Id);

        Assert.Equal(endpoint, Assert.Single(_host.Pushes.Pushes).Endpoint);
    }

    /// <summary>Проверяет, что выход с адресом доставки отписывает это устройство, а другое остаётся.</summary>
    [Fact]
    public async Task LogoutWithEndpointRevokesThisDevice()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");
        var phone = await _host.AddPushSubscriptionAsync(user.Id);
        var laptop = await _host.AddPushSubscriptionAsync(user.Id);

        await LogoutAsync(user.Id, "token-1", phone);
        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(laptop, Assert.Single(_host.Pushes.Pushes).Endpoint);
    }

    /// <summary>Проверяет, что выход без адреса доставки и выход с чужим адресом подписок не трогают.</summary>
    [Fact]
    public async Task LogoutWithoutOwnEndpointLeavesSubscriptions()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");
        await _host.StoreRefreshTokenAsync(user.Id, "token-2");
        var own = await _host.AddPushSubscriptionAsync(user.Id);
        var foreign = await _host.AddPushSubscriptionAsync(other.Id);

        await LogoutAsync(user.Id, "token-1", pushEndpoint: null);
        await LogoutAsync(user.Id, "token-2", foreign);
        await _host.OfferExtensionsAsync(user.Id, other.Id);

        Assert.Equal([own, foreign], _host.Pushes.Pushes.Select(p => p.Endpoint));
    }

    private Task LogoutAsync(Guid userId, string refreshToken, string? pushEndpoint) =>
        _host.CallAsync<ISessionCoordinator>(
            sessions => sessions.LogoutAsync(userId, refreshToken, pushEndpoint, CancellationToken.None));
}
