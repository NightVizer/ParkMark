using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Options;
using ParkMark.ExternalChannels.Push;
using ParkMark.Models.Entity;
using Transport = Lib.Net.Http.WebPush;

namespace ParkMark.ExternalChannels.WebPush
{
    internal sealed class WebPushSender : IWebPushSender
    {
        private readonly Transport.PushServiceClient _client;
        private readonly WebPushOptions _options;

        public WebPushSender(HttpClient httpClient, IOptions<WebPushOptions> options)
        {
            _client = new Transport.PushServiceClient(httpClient) { AutoRetryAfter = false };
            _options = options.Value;
        }

        public async Task<PushDeliveryResult> SendAsync(
            PushSubscription subscription, PushMessage message, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (!subscription.IsActive() || !PushEndpointPolicy.Allows(subscription.Endpoint, _options.AllowedEndpointHosts))
                return PushDeliveryResult.SubscriptionInvalid;

            if (!_options.HasSenderCredentials)
                return PushDeliveryResult.Failed;

            var target = new Transport.PushSubscription { Endpoint = subscription.Endpoint! };
            target.SetKey(Transport.PushEncryptionKeyName.P256DH, subscription.P256dh!);
            target.SetKey(Transport.PushEncryptionKeyName.Auth, subscription.Auth!);

            var pushMessage = new Transport.PushMessage(PushPayloadEncoder.Encode(message));

            using var authentication = new VapidAuthentication(
                _options.VapidPublicKey, _options.VapidPrivateKey)
            {
                Subject = _options.VapidSubject
            };

            try
            {
                await _client.RequestPushMessageDeliveryAsync(
                    target, pushMessage, authentication, ct);

                return PushDeliveryResult.Delivered;
            }
            catch (Transport.PushServiceClientException exception)
            {
                return PushResponseClassifier.Classify(exception.StatusCode);
            }
            catch (HttpRequestException)
            {
                return PushDeliveryResult.Failed;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return PushDeliveryResult.Failed;
            }
        }
    }
}
