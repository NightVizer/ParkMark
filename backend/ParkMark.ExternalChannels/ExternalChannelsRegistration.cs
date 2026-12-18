using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.ExternalChannels.Map;
using ParkMark.ExternalChannels.Notifications;
using ParkMark.ExternalChannels.Push;
using ParkMark.ExternalChannels.WebPush;

namespace ParkMark.ExternalChannels;

public static class ExternalChannelsRegistration
{
    public static IServiceCollection AddExternalChannels(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<WebPushOptions>()
            .Bind(configuration.GetSection(WebPushOptions.SectionName))
            .Validate(push => !string.IsNullOrWhiteSpace(push.VapidPublicKey),
                "Push:VapidPublicKey не задан. Задайте открытый ключ VAPID в настройках или переменной окружения Push__VapidPublicKey.")
            .Validate(push => push.HasSenderCredentials ||
                (string.IsNullOrWhiteSpace(push.VapidPrivateKey) && string.IsNullOrWhiteSpace(push.VapidSubject)),
                "Для отправки Web Push задайте Push:VapidPrivateKey и Push:VapidSubject вместе.")
            .Validate(push => push.CanSignPush(),
                "Проверьте пару ключей Push:VapidPublicKey и Push:VapidPrivateKey и контакт Push:VapidSubject.")
            .ValidateOnStart();

        services.AddHttpClient<IWebPushSender, WebPushSender>()
            .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false
            })
            .RemoveAllLoggers();

        services.AddSignalR();
        services.AddSingleton<IMapUpdatePublisher, SignalRMapUpdatePublisher>();
        services.AddSingleton<INotificationUpdatePublisher, SignalRNotificationUpdatePublisher>();

        return services;
    }
}
