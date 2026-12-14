using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ParkMark.Utility.Logging;

/// <summary>Единая точка регистрации технического журнала. Вывод настраивается провайдерами .NET.</summary>
public static class UtilityLoggingRegistration
{
    /// <summary>
    /// Регистрирует журнал и контекст журнала. Фабрика журналов .NET заменяется защищённой: сбой провайдера вывода
    /// не меняет исход операции.
    /// </summary>
    public static IServiceCollection AddUtilityLogging(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddLogging();
        services.Replace(ServiceDescriptor.Singleton<ILoggerFactory>(provider => new GuardedLoggerFactory(
            new LoggerFactory(
                provider.GetServices<ILoggerProvider>(),
                provider.GetRequiredService<IOptionsMonitor<LoggerFilterOptions>>(),
                provider.GetService<IOptions<LoggerFactoryOptions>>(),
                provider.GetService<IExternalScopeProvider>()))));
        services.TryAddSingleton<AsyncLocalLogContext>();
        services.TryAddSingleton<ILogContextAccessor>(provider => provider.GetRequiredService<AsyncLocalLogContext>());
        services.TryAddSingleton<ILogContextScopeFactory>(provider => provider.GetRequiredService<AsyncLocalLogContext>());
        services.TryAddSingleton(typeof(IAppLogger<>), typeof(MicrosoftLoggerAdapter<>));
        return services;
    }
}
