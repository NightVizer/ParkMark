using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ParkMark.Input.Tests.Infrastructure;

/// <summary>
/// Приложение для проверок документа OpenAPI без базы данных: настройки заданы, но к PostgreSQL никто не обращается.
/// </summary>
public sealed class ContractApplication : WebApplicationFactory<Program>
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        foreach (var (key, value) in TestSettings.Defaults)
            builder.UseSetting(key, value);
        builder.UseSetting("ConnectionStrings:ParkMark", "Host=localhost;Database=unused");
        builder.UseSetting("Coordination:ParkingId", Guid.NewGuid().ToString());
    }
}

/// <summary>Настройки приложения, общие для всех тестов входного слоя.</summary>
internal static class TestSettings
{
    /// <summary>Адрес клиента, которому CORS разрешает запросы.</summary>
    public const string ClientOrigin = "https://client.parkmark.test";

    /// <summary>Открытый ключ VAPID, который приложение отдаёт клиенту.</summary>
    public const string VapidPublicKey = "BParkMarkTestVapidPublicKey";

    /// <summary>
    /// Настройки, без которых приложение не стартует: ключ подписи access-токенов (в тестах — постоянный, в работе —
    /// только из секретов), адрес клиента и открытый ключ VAPID. Запуск по времени в тестах выключен, лимит частоты не мешает тестам с
    /// многими запросами в одном приложении.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Defaults { get; } = new Dictionary<string, string>
    {
        ["TimeTriggers:Enabled"] = "false",
        ["Jwt:SigningKey"] = "parkmark-test-signing-key-256-bits-minimum!",
        ["Cors:AllowedOrigins:0"] = ClientOrigin,
        ["RateLimiting:PermitLimit"] = "10000",
        ["Push:VapidPublicKey"] = VapidPublicKey,
        ["Push:VapidPrivateKey"] = "",
        ["Push:VapidSubject"] = ""
    };
}
