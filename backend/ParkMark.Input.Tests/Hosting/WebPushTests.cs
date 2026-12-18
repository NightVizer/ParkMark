using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.ExternalChannels.Push;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Hosting;

public sealed class WebPushTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    private static readonly PushMessage Message =
        new(Guid.NewGuid(), NotificationType.BookingReminder, "Напоминание", "Текст", "/bookings/current");

    [Theory]
    [InlineData(HttpStatusCode.Created, PushDeliveryResult.Delivered)]
    [InlineData(HttpStatusCode.NotFound, PushDeliveryResult.SubscriptionInvalid)]
    [InlineData(HttpStatusCode.Gone, PushDeliveryResult.SubscriptionInvalid)]
    [InlineData(HttpStatusCode.Redirect, PushDeliveryResult.Failed)]
    [InlineData(HttpStatusCode.TooManyRequests, PushDeliveryResult.Failed)]
    [InlineData(HttpStatusCode.ServiceUnavailable, PushDeliveryResult.Failed)]
    public async Task SendsOneEncryptedRequestAndClassifiesProviderResponse(
        HttpStatusCode status, PushDeliveryResult expected)
    {
        using var handler = new PushHandler(status);
        await using var app = WithTransport(handler);
        var sender = app.Services.GetRequiredService<IWebPushSender>();
        const string endpoint = "https://fcm.googleapis.com/fcm/send/subscription";

        var result = await sender.SendAsync(Subscription(endpoint), Message, CancellationToken.None);

        Assert.Equal(expected, result);
        Assert.Equal(1, handler.Attempts);
        Assert.Equal(endpoint, handler.Endpoint);
        Assert.Equal("vapid", handler.AuthenticationScheme);
        Assert.Equal(["aes128gcm"], handler.ContentEncodings);
        Assert.Equal("900", handler.Ttl);
    }

    [Theory]
    [InlineData("https://127.0.0.1/token")]
    [InlineData("http://fcm.googleapis.com/token")]
    [InlineData("https://fcm.googleapis.com.evil.example/token")]
    [InlineData("https://web.push.apple.com.evil.example/token")]
    [InlineData("https://fcm.googleapis.com:444/token")]
    public async Task RejectsUntrustedEndpointWithoutSending(string endpoint)
    {
        using var handler = new PushHandler(HttpStatusCode.Created);
        await using var app = WithTransport(handler);
        var sender = app.Services.GetRequiredService<IWebPushSender>();

        var result = await sender.SendAsync(Subscription(endpoint), Message, CancellationToken.None);

        Assert.Equal(PushDeliveryResult.SubscriptionInvalid, result);
        Assert.Equal(0, handler.Attempts);
    }

    private WebApplicationFactory<Program> WithTransport(PushHandler handler)
    {
        using var vapid = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var keys = vapid.ExportParameters(true);
        var publicKey = PublicKey(keys.Q);
        var privateKey = WebEncoders.Base64UrlEncode(keys.D!);
        return application.WithWebHostBuilder(builder => builder
            .UseSetting("Push:VapidSubject", "mailto:push@example.test")
            .UseSetting("Push:VapidPublicKey", publicKey)
            .UseSetting("Push:VapidPrivateKey", privateKey)
            .ConfigureServices(services => services.AddHttpClient(nameof(IWebPushSender))
                .ConfigurePrimaryHttpMessageHandler(() => handler)));
    }

    private static PushSubscription Subscription(string endpoint)
    {
        using var subscriber = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return new PushSubscription(Guid.NewGuid(), endpoint, PublicKey(subscriber.ExportParameters(false).Q),
            WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16)), DateTimeOffset.UtcNow);
    }

    private static string PublicKey(ECPoint point) => WebEncoders.Base64UrlEncode([4, .. point.X!, .. point.Y!]);

    private sealed class PushHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public int Attempts { get; private set; }
        public string? Endpoint { get; private set; }
        public string? AuthenticationScheme { get; private set; }
        public string[] ContentEncodings { get; private set; } = [];
        public string? Ttl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Attempts++;
            Endpoint = request.RequestUri!.AbsoluteUri;
            AuthenticationScheme = request.Headers.Authorization?.Scheme;
            ContentEncodings = request.Content?.Headers.ContentEncoding.ToArray() ?? [];
            Ttl = request.Headers.GetValues("TTL").Single();
            var response = new HttpResponseMessage(status);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
            return Task.FromResult(response);
        }
    }
}
