using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Text;

namespace ParkMark.ExternalChannels.WebPush
{
    internal sealed class WebPushSender : IWebPushSender
    {
        private readonly PushServiceClient _client;
        private readonly WebPushOptions _options;

        public WebPushSender(HttpClient httpClient, IOptions<WebPushOptions> options)
        {
            _client = new PushServiceClient(httpClient) { AutoRetryAfter = false };
            _options = options.Value;
        }
        public async Task<WebPushSendOutcome> SendAsync(WebPushMessage message, PushSubscriptionData subscription, CancellationToken ct = default)
        {
            var target = new PushSubscription { Endpoint = subscription.Endpoint };
            target.SetKey(PushEncryptionKeyName.P256DH, subscription.P256dh);
            target.SetKey(PushEncryptionKeyName.Auth, subscription.Auth);

            var pushMessage = new PushMessage(PushPayloadEncoder.Encode(message));

            using var authentication = new VapidAuthentication(
                _options.PublicKey, _options.PrivateKey)
            {
                Subject = _options.Subject
            };

            try
            {
                await _client.RequestPushMessageDeliveryAsync(
                    target, pushMessage, authentication, ct);

                return WebPushSendOutcome.Accepted;
            }
            catch(PushServiceClientException exception)
            {
                return PushResponseClassifier.Classify(exception.StatusCode);
            }
            catch(HttpRequestException)
            {
                return WebPushSendOutcome.Failed;
            }
            catch(OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return WebPushSendOutcome.Failed;
            }
        }
    }
}
