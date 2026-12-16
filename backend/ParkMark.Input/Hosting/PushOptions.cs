namespace ParkMark.Input.Hosting;

/// <summary>
/// Настройки push (секция <c>Push</c>): открытый ключ VAPID, который клиент получает для подписки устройства.
/// Публичный, потому что его получает контроллер push-подписок.
/// </summary>
public sealed class PushOptions
{
    /// <summary>Имя секции настроек.</summary>
    public const string SectionName = "Push";

    /// <summary>Открытый ключ VAPID; непустой, проверяется при старте.</summary>
    public string VapidPublicKey { get; set; } = "";
}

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
