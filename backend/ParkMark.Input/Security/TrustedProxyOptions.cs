using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace ParkMark.Input.Security;

/// <summary>
/// Доверенные прокси из секции «ForwardedHeaders»: только от них принимается <c>X-Forwarded-For</c>, и тогда адресом
/// клиента (для ограничения частоты) считается адрес из заголовка. Оба списка пусты — заголовок не учитывается.
/// </summary>
internal sealed class TrustedProxyOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "ForwardedHeaders";

    /// <summary>Адреса доверенных прокси, например <c>10.0.0.5</c>.</summary>
    public string[] KnownProxies { get; set; } = [];

    /// <summary>Сети доверенных прокси в нотации CIDR, например <c>10.0.0.0/8</c>.</summary>
    public string[] KnownNetworks { get; set; } = [];

    /// <summary>Все адреса и сети записаны верно.</summary>
    public bool IsValid() =>
        KnownProxies.All(proxy => IPAddress.TryParse(proxy, out _))
        && KnownNetworks.All(network => network.Contains('/', StringComparison.Ordinal)
                                        && System.Net.IPNetwork.TryParse(network, out _));

    /// <summary>
    /// Настраивает разбор заголовков прокси. Списки по умолчанию (loopback) очищаются; без доверенных прокси разбор
    /// выключен целиком, потому что с пустыми списками ASP.NET Core доверял бы любому адресу.
    /// </summary>
    public void Apply(ForwardedHeadersOptions forwarded)
    {
        forwarded.KnownProxies.Clear();
        forwarded.KnownIPNetworks.Clear();
        foreach (var proxy in KnownProxies)
            forwarded.KnownProxies.Add(IPAddress.Parse(proxy));
        foreach (var network in KnownNetworks)
            forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));

        forwarded.ForwardedHeaders = KnownProxies.Length + KnownNetworks.Length > 0
            ? ForwardedHeaders.XForwardedFor
            : ForwardedHeaders.None;
    }

    /// <summary>Регистрирует настройку с проверкой при старте и разбор заголовков прокси по ней.</summary>
    public static IServiceCollection AddTrustedProxies(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TrustedProxyOptions>()
            .Bind(configuration.GetSection(SectionName))
            .Validate(proxies => proxies.IsValid(),
                "ForwardedHeaders:KnownProxies должен содержать IP-адреса, ForwardedHeaders:KnownNetworks — сети вида 10.0.0.0/8.")
            .ValidateOnStart();
        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<TrustedProxyOptions>>((forwarded, proxies) => proxies.Value.Apply(forwarded));
        return services;
    }
}
