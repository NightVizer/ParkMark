using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.History;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;

namespace ParkMark.Coordination;

/// <summary>Единая точка регистрации слоя координации сценариев.</summary>
public static class CoordinationRegistration
{
    /// <summary>
    /// Регистрирует настройки из секции «Coordination», координаторы и их общие службы; повторный вызов не дублирует
    /// регистрации. Требует уже зарегистрированных бизнес-логики, доступа к БД, журнала Utility, сигнала карты
    /// (<c>IMapUpdatePublisher</c>) и <see cref="TimeProvider"/>.
    /// </summary>
    public static IServiceCollection AddCoordination(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(CoordinationOptions.SectionName);
        services.AddOptions();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IConfigureOptions<CoordinationOptions>>(
            new ConfigureFromConfigurationOptions<CoordinationOptions>(section)));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IOptionsChangeTokenSource<CoordinationOptions>>(
            new ConfigurationChangeTokenSource<CoordinationOptions>(section)));
        services.TryAddScoped<ScenarioRunner>();
        services.TryAddScoped<ParkingSnapshotReader>();
        services.TryAddScoped<AccessGuard>();
        services.TryAddScoped<RefreshTokenStore>();
        services.TryAddSingleton<RefreshTokenHasher>();
        services.TryAddSingleton<IEmployeeDirectory, InCodeEmployeeDirectory>();
        services.TryAddScoped<IAccountCoordinator, AccountCoordinator>();
        services.TryAddScoped<ISessionCoordinator, SessionCoordinator>();
        services.TryAddScoped<IHistoryRecorder, HistoryRecorder>();
        services.TryAddScoped<ISpotChangeCoordinator, SpotChangeCoordinator>();
        services.TryAddScoped<IOccupancyCoordinator, OccupancyCoordinator>();
        services.TryAddScoped<IParkingMapCoordinator, ParkingMapCoordinator>();
        return services;
    }
}
