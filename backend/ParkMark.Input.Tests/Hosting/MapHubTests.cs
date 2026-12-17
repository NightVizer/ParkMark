using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.ExternalChannels.Map;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Hosting;

public sealed class MapHubTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    [Fact]
    public async Task HubRequiresAccessTokenAndQueryTokenDoesNotAuthorizeRestApi()
    {
        using var anonymous = application.CreateClient();
        using var authorized = application.CreateAuthorizedClient();
        var token = authorized.DefaultRequestHeaders.Authorization!.Parameter!;

        using var denied = await anonymous.PostAsync("/hubs/map/negotiate?negotiateVersion=1", null);
        using var accepted = await authorized.PostAsync("/hubs/map/negotiate?negotiateVersion=1", null);
        using var rest = await anonymous.GetAsync($"/api/v1/push/public-key?access_token={token}");

        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, rest.StatusCode);
    }

    [Fact]
    public async Task HubCorsAllowsSignalRHeadersForConfiguredClient()
    {
        using var client = application.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/hubs/map/negotiate");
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

    private static Task SendFrameAsync(WebSocket socket, string json, CancellationToken ct) =>
        socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json + '\u001e')), WebSocketMessageType.Text, true, ct);

    private static async Task<JsonElement> ReadFrameAsync(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var frame = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
            Assert.Equal(WebSocketMessageType.Text, result.MessageType);
            frame.Write(buffer, 0, result.Count);
            if (!result.EndOfMessage)
                continue;

            var message = Encoding.UTF8.GetString(frame.ToArray());
            Assert.EndsWith("\u001e", message);
            using var document = JsonDocument.Parse(message[..^1]);
            if (!document.RootElement.TryGetProperty("type", out var type) || type.GetInt32() != 6)
                return document.RootElement.Clone();
            frame.SetLength(0);
        }
    }
}
