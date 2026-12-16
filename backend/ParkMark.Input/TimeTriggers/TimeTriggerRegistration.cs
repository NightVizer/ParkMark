using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ParkMark.Input.TimeTriggers;

/// <summary>«Запуск по времени»: настройки, задания и фоновый цикл.</summary>
internal static class TimeTriggerRegistration
{
    /// <summary>Регистрирует цикл и три задания. Интервал не больше нуля не даёт приложению стартовать.</summary>
    public static IServiceCollection AddTimeTriggers(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<TimeTriggerOptions>()
            .Bind(configuration.GetSection(TimeTriggerOptions.SectionName))
            .Validate(triggers => triggers.Interval > TimeSpan.Zero, "TimeTriggers:Interval должен быть больше нуля.")
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ITimeTriggerJob, BookingDeadlineJob>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ITimeTriggerJob, ParkingDayChangeJob>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ITimeTriggerJob, NotificationRetryJob>());
        services.AddHostedService<TimeTriggerService>();
        return services;
    }
}
