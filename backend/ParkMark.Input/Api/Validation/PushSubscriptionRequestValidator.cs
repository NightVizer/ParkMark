using Microsoft.Extensions.Options;
using ParkMark.ExternalChannels.WebPush;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Validation;

internal sealed class PushSubscriptionRequestValidator(IOptions<WebPushOptions> options)
    : RequestValidator<PushSubscribeRequest>
{
    protected override void Validate(PushSubscribeRequest request, ValidationErrors errors)
    {
        if (!PushEndpointPolicy.Allows(request.Endpoint, options.Value.AllowedEndpointHosts))
            errors.Add("endpoint", "Укажите HTTPS-адрес разрешённого push-сервиса.");
        if (!PushSubscriptionKeys.IsValidPublicKey(request.P256dh))
            errors.Add("p256dh", "Укажите открытый ключ P-256 из подписки браузера.");
        if (!PushSubscriptionKeys.IsValidAuthSecret(request.Auth))
            errors.Add("auth", "Укажите секрет из подписки браузера.");
    }
}
