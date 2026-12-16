namespace ParkMark.Input.Push;

/// <summary>Регистрация настроек push.</summary>
internal static class PushRegistration
{
    /// <summary>Регистрирует настройки push. Пустой открытый ключ VAPID не даёт приложению стартовать.</summary>
    public static IServiceCollection AddPushOptions(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<PushOptions>()
            .Bind(configuration.GetSection(PushOptions.SectionName))
            .Validate(push => !string.IsNullOrWhiteSpace(push.VapidPublicKey),
                "Push:VapidPublicKey не задан. Задайте открытый ключ VAPID в настройках или переменной окружения Push__VapidPublicKey.")
            .ValidateOnStart();
        return services;
    }
}
