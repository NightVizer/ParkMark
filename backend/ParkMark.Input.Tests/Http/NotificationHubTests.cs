using System.Net;
using System.Net.WebSockets;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.ExternalChannels.Notifications;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;
using static ParkMark.Input.Tests.Infrastructure.SignalRFrames;

namespace ParkMark.Input.Tests.Http;

[Collection(PostgresCollection.Name)]
public sealed class NotificationHubTests(PostgresDatabase database)
{
    [Fact]
    public async Task SavedAndReadNotificationsUpdateAllOwnerConnectionsOnly()
    {
        await using var app = await InputTestApplication.StartAsync(database);
        await app.AddFloorAsync("1", new ParkingSpot("A1"));
        // Срок JWT, выданного с тестовым временем, должен быть в будущем и для транспорта WebSocket.
        var startDay = new[] { DateTime.UtcNow.Date, InputTestApplication.StartTime.UtcDateTime.Date }.Max();
        app.Time.SetUtcNow(new DateTimeOffset(startDay.AddDays(1).AddHours(7), TimeSpan.Zero));
        using var client = app.CreateClient();
        var owner = await client.RegisterAsync("EMP001");
        await client.RegisterAsync("EMP002");
        using var booking = await client.SendWithTokenAsync(HttpMethod.Post, "/api/v1/bookings", owner.AccessToken());
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);

        app.Time.Advance(TimeSpan.FromHours(1));
        owner = await client.LoginAsync("EMP001");
        var other = await client.LoginAsync("EMP002");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        using var firstTab = await OpenAsync(app, owner.AccessToken(), ct);
        using var secondTab = await OpenAsync(app, owner.AccessToken(), ct);
        using var otherUser = await OpenAsync(app, other.AccessToken(), ct);

        await app.ProcessDueDeadlinesAsync();

        var notificationId = await ReadUpdateAsync(firstTab, ct);
        Assert.Equal(notificationId, await ReadUpdateAsync(secondTab, ct));
        var path = $"/api/v1/notifications/{notificationId:D}";
        using var details = await client.SendWithTokenAsync(HttpMethod.Get, path, owner.AccessToken());
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        Assert.Equal(1, await client.UnreadCountAsync(owner.AccessToken()));

        using var marked = await client.SendWithTokenAsync(HttpMethod.Post, $"{path}/read", owner.AccessToken());
        Assert.Equal(HttpStatusCode.NoContent, marked.StatusCode);
        Assert.Equal(notificationId, await ReadUpdateAsync(firstTab, ct));
        Assert.Equal(notificationId, await ReadUpdateAsync(secondTab, ct));
        Assert.Equal(0, await client.UnreadCountAsync(owner.AccessToken()));

        var updates = app.Services.GetRequiredService<INotificationUpdatePublisher>();
        using var repeated = await client.SendWithTokenAsync(HttpMethod.Post, $"{path}/read", owner.AccessToken());
        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);
        var ownMarker = Guid.NewGuid();
        await updates.PublishAsync(owner.UserId(), ownMarker, ct);
        Assert.Equal(ownMarker, await ReadUpdateAsync(firstTab, ct));
        Assert.Equal(ownMarker, await ReadUpdateAsync(secondTab, ct));

        var otherMarker = Guid.NewGuid();
        await updates.PublishAsync(other.UserId(), otherMarker, ct);
        Assert.Equal(otherMarker, await ReadUpdateAsync(otherUser, ct));
    }

    private static async Task<WebSocket> OpenAsync(InputTestApplication app, string token, CancellationToken ct)
    {
        var socket = await app.Server.CreateWebSocketClient()
            .ConnectAsync(new Uri($"ws://localhost{NotificationsHub.Route}?access_token={token}"), ct);
        try
        {
            await SendFrameAsync(socket, """{"protocol":"json","version":1}""", ct);
            Assert.Empty((await ReadFrameAsync(socket, ct)).EnumerateObject());
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static async Task<Guid> ReadUpdateAsync(WebSocket socket, CancellationToken ct)
    {
        var frame = await ReadFrameAsync(socket, ct);
        Assert.Equal("NotificationsUpdated", frame.GetProperty("target").GetString());
        var payload = Assert.Single(frame.GetProperty("arguments").EnumerateArray());
        var property = Assert.Single(payload.EnumerateObject());
        Assert.Equal("notificationId", property.Name);
        return property.Value.GetGuid();
    }
}
