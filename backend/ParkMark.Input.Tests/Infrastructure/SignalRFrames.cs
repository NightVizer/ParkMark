using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace ParkMark.Input.Tests.Infrastructure;

internal static class SignalRFrames
{
    public static Task SendFrameAsync(WebSocket socket, string json, CancellationToken ct) =>
        socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json + '\u001e')), WebSocketMessageType.Text, true, ct);

    public static async Task<JsonElement> ReadFrameAsync(WebSocket socket, CancellationToken ct)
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
