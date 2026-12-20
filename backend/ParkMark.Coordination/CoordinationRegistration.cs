using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Bookings;
using ParkMark.Coordination.History;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Offline;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;

namespace ParkMark.Coordination;

/// <summary>Единая точка регистрации слоя координации сценариев.</summary>
public static class CoordinationRegistration
{
    /// <summary>
    /// Регистрирует настройки из секции «Coordination» (неверное окно терпимости refresh-токена не даёт приложению
    /// стартовать), координаторы и их общие службы; повторный вызов не дублирует
    /// регистрации. Требует уже зарегистрированных бизнес-логики, доступа к БД, журнала Utility, сигнала карты
    /// (<c>IMapUpdatePublisher</c>), отправки push (<c>IWebPushSender</c>) и <see cref="TimeProvider"/>.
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
        // ValidateOnStart при каждом вызове добавляет регистрацию: проверка ставится один раз, вместе с проверяющим.
        if (!services.Any(descriptor => descriptor.ImplementationType == typeof(CoordinationOptionsValidator)))
        {
            services.AddSingleton<IValidateOptions<CoordinationOptions>, CoordinationOptionsValidator>();
            services.AddOptions<CoordinationOptions>().ValidateOnStart();
        }
        services.TryAddScoped<ScenarioRunner>();
        services.TryAddScoped<ParkingSnapshotReader>();
        services.TryAddScoped<MapSignal>();
        services.TryAddScoped<DueTriggerBatch>();
        services.TryAddSingleton<ParkingCalendar>();
        services.TryAddScoped<BookingLifecycle>();
        services.TryAddScoped<OccupancyQuestionStore>();
        services.TryAddScoped<OfflineConflictReader>();
        services.TryAddScoped<OfflineConflictRechecker>();
        services.TryAddScoped<SpotViews>();
        services.TryAddScoped<BookingViews>();
        services.TryAddScoped<PushDelivery>();
        services.TryAddScoped<PushSubscriptionStore>();
        services.TryAddScoped<INotificationOutbox, NotificationOutbox>();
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
        services.TryAddScoped<IAdminSpotCoordinator, AdminSpotCoordinator>();
        services.TryAddScoped<IParkingDayCoordinator, ParkingDayCoordinator>();
        services.TryAddScoped<IBookingCoordinator, BookingCoordinator>();
        services.TryAddScoped<INotificationCoordinator, NotificationCoordinator>();
        services.TryAddScoped<IOfflineSyncCoordinator, OfflineSyncCoordinator>();
        services.TryAddScoped<IConflictAdminCoordinator, ConflictAdminCoordinator>();
        services.TryAddScoped<IHistoryCoordinator, HistoryCoordinator>();
        return services;
    }
}
