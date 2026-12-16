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
    /// <summary>Настройки, без которых приложение не стартует; запуск по времени в тестах выключен.</summary>
    public static IReadOnlyDictionary<string, string> Defaults { get; } = new Dictionary<string, string>
    {
        ["TimeTriggers:Enabled"] = "false"
    };
}
