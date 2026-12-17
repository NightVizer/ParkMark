using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ParkMark.BusinessLogic;
using ParkMark.Coordination;
using ParkMark.DataAccess;
using ParkMark.ExternalChannels;
using ParkMark.ExternalChannels.WebPush;
using ParkMark.Input.Push;
using ParkMark.Input.TimeTriggers;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Hosting;

/// <summary>Сборка приложения: единственное место, которое знает конкретные классы всех слоёв.</summary>
internal static class InputRegistration
{
    /// <summary>Регистрирует слои и входной слой по областям. Собственной логики нет.</summary>
    public static IServiceCollection AddInput(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<PushOptions>().Configure<IOptions<WebPushOptions>>(
            (push, webPush) => push.VapidPublicKey = webPush.Value.VapidPublicKey);

        return services
            .AddLayers(configuration)
            .AddApiPlatform()
            .AddApiSecurity(configuration)
            .AddTimeTriggers(configuration)
            .AddExternalChannels(configuration);
    }

    /// <summary>Время, журнал Utility, бизнес-логика, доступ к БД и координация.</summary>
    private static IServiceCollection AddLayers(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddUtilityLogging();
        services.AddBusinessLogic();
        services.AddDataAccess((_, options) =>
        {
            var connectionString = configuration.GetConnectionString("ParkMark")
                ?? throw new InvalidOperationException("Не задана строка подключения ParkMark.");
            options.UseNpgsql(connectionString);
        });
        services.AddCoordination(configuration);
        return services;
    }
}
