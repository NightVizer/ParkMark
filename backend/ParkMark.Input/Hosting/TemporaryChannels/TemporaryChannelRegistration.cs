using Microsoft.Extensions.DependencyInjection.Extensions;
using ParkMark.ExternalChannels.Map;
using ParkMark.ExternalChannels.Push;

namespace ParkMark.Input.Hosting.TemporaryChannels;

/// <summary>
/// Временные каналы push и карты. Когда появятся настоящие каналы, папка удаляется целиком, а вызов заменяется
/// регистрацией слоя внешних каналов.
/// </summary>
internal static class TemporaryChannelRegistration
{
    /// <summary>Регистрирует заглушки, которые только пишут в журнал.</summary>
    public static IServiceCollection AddTemporaryChannels(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IWebPushSender, LoggingWebPushSender>();
        services.TryAddSingleton<IMapUpdatePublisher, LoggingMapUpdatePublisher>();
        return services;
    }
}
