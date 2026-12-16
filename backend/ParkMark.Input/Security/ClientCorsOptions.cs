namespace ParkMark.Input.Security;

/// <summary>Адреса клиента, которым браузер разрешает запросы к API, из секции «Cors».</summary>
internal sealed class ClientCorsOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Cors";

    /// <summary>Адреса клиента (схема, хост, порт). Пустой список — браузерам с других адресов доступа нет.</summary>
    public string[] AllowedOrigins { get; set; } = [];
}
