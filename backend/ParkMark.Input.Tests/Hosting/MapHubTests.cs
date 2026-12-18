using System.Net;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.ExternalChannels.Map;
using ParkMark.ExternalChannels.Notifications;
using ParkMark.Input.Tests.Infrastructure;
using static ParkMark.Input.Tests.Infrastructure.SignalRFrames;

namespace ParkMark.Input.Tests.Hosting;

public sealed class MapHubTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    [Theory]
    [InlineData(ParkingMapHub.Route)]
    [InlineData(NotificationsHub.Route)]
    public async Task HubRequiresAccessTokenAndQueryTokenDoesNotAuthorizeRestApi(string route)
    {
        using var anonymous = application.CreateClient();
        using var authorized = application.CreateAuthorizedClient();
        var token = authorized.DefaultRequestHeaders.Authorization!.Parameter!;

        using var denied = await anonymous.PostAsync($"{route}/negotiate?negotiateVersion=1", null);
        using var accepted = await authorized.PostAsync($"{route}/negotiate?negotiateVersion=1", null);
        using var rest = await anonymous.GetAsync($"/api/v1/push/public-key?access_token={token}");

        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, rest.StatusCode);
    }

    [Theory]
    [InlineData(ParkingMapHub.Route)]
    [InlineData(NotificationsHub.Route)]
    public async Task HubCorsAllowsSignalRHeadersForConfiguredClient(string route)
    {
        using var client = application.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, $"{route}/negotiate");
        request.Headers.Add("Origin", TestSettings.ClientOrigin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,x-signalr-user-agent");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(TestSettings.ClientOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
    }

    [Fact]
    public async Task MapUpdatesReachSubscribedParkingGroupAndStopAfterUnsubscribe()
    {
        using var http = application.CreateAuthorizedClient();
        var token = http.DefaultRequestHeaders.Authorization!.Parameter!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var ct = timeout.Token;
        using var socket = await application.Server.CreateWebSocketClient()
            .ConnectAsync(new Uri($"ws://localhost/hubs/map?access_token={token}"), ct);
        var publisher = application.Services.GetRequiredService<IMapUpdatePublisher>();
        var parking = Guid.NewGuid();
        var otherParking = Guid.NewGuid();
        var spot = Guid.NewGuid();

        await SendFrameAsync(socket, """{"protocol":"json","version":1}""", ct);
        Assert.Empty((await ReadFrameAsync(socket, ct)).EnumerateObject());
        await InvokeAsync(socket, "Subscribe", parking, ct);

        await publisher.PublishAsync(otherParking, [Guid.NewGuid()], ct);
        await publisher.PublishAsync(parking, [spot], ct);
        await AssertUpdateAsync(socket, parking, spot, ct);

        await InvokeAsync(socket, "Unsubscribe", parking, ct);
        await InvokeAsync(socket, "Subscribe", otherParking, ct);
        await publisher.PublishAsync(parking, [Guid.NewGuid()], ct);
        await publisher.PublishAsync(otherParking, [spot], ct);
        await AssertUpdateAsync(socket, otherParking, spot, ct);
    }

    private static async Task AssertUpdateAsync(WebSocket socket, Guid parking, Guid spot, CancellationToken ct)
    {
        var message = await ReadFrameAsync(socket, ct);
        Assert.Equal("MapUpdated", message.GetProperty("target").GetString());
        var payload = Assert.Single(message.GetProperty("arguments").EnumerateArray());
        Assert.Equal(parking, payload.GetProperty("parkingId").GetGuid());
        Assert.Equal(spot, Assert.Single(payload.GetProperty("spotIds").EnumerateArray()).GetGuid());
    }

    private static async Task InvokeAsync(WebSocket socket, string method, Guid parking, CancellationToken ct)
    {
        var frame = JsonSerializer.Serialize(new { type = 1, invocationId = "1", target = method, arguments = new[] { parking } });
        await SendFrameAsync(socket, frame, ct);
        var response = await ReadFrameAsync(socket, ct);
        Assert.Equal(3, response.GetProperty("type").GetInt32());
        Assert.Equal("1", response.GetProperty("invocationId").GetString());
        Assert.False(response.TryGetProperty("error", out _), response.ToString());
    }
}
