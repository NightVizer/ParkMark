using System.Net;
using Microsoft.AspNetCore.Hosting;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Hosting;

/// <summary>Настройки безопасности: ключ подписи access-токенов и адреса клиента для CORS.</summary>
public sealed class SecuritySettingsTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    /// <summary>Без ключа подписи или с ключом короче 256 бит приложение не стартует.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("0123456789abcdef0123456789abcde")]
    public async Task ApplicationDoesNotStartWithoutStrongSigningKey(string signingKey)
    {
        await using var app = application.WithWebHostBuilder(builder => builder.UseSetting("Jwt:SigningKey", signingKey));

        var error = Record.Exception(() => app.CreateClient());

        Assert.NotNull(error);
        Assert.Contains("Jwt", ExceptionText.Flatten(error));
    }

    /// <summary>Неверный адрес или сеть доверенного прокси в настройках не дают приложению стартовать.</summary>
    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "not-an-address")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "10.0.0.0/99")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "10.0.0.1")]
    [InlineData("ForwardedHeaders:KnownProxies:0", "10")]
    public async Task ApplicationDoesNotStartWithInvalidTrustedProxy(string key, string value)
    {
        await using var app = application.WithWebHostBuilder(builder => builder.UseSetting(key, value));

        var error = Record.Exception(() => app.CreateClient());

        Assert.NotNull(error);
        Assert.Contains("ForwardedHeaders", ExceptionText.Flatten(error));
    }

    /// <summary>
    /// Окно терпимости к повтору refresh-токена вне 0–5 минут не даёт приложению стартовать: отрицательное выключало
    /// бы окно незаметно, слишком длинное — обнаружение кражи.
    /// </summary>
    [Theory]
    [InlineData("-00:00:01")]
    [InlineData("00:05:01")]
    public async Task ApplicationDoesNotStartWithInvalidRefreshTokenReuseGrace(string grace)
    {
        await using var app = application.WithWebHostBuilder(builder =>
            builder.UseSetting("Coordination:RefreshTokenReuseGrace", grace));

        var error = Record.Exception(() => app.CreateClient());

        Assert.NotNull(error);
        Assert.Contains("Coordination:RefreshTokenReuseGrace", ExceptionText.Flatten(error));
    }

    /// <summary>Предел обменов refresh-токена с одного адреса должен быть больше нуля.</summary>
    [Fact]
    public async Task ApplicationDoesNotStartWithNonPositiveRefreshAddressLimit()
    {
        await using var app = application.WithWebHostBuilder(builder =>
            builder.UseSetting("RateLimiting:RefreshAddressPermitLimit", "0"));

        var error = Record.Exception(() => app.CreateClient());

        Assert.NotNull(error);
        Assert.Contains("RateLimiting:RefreshAddressPermitLimit", ExceptionText.Flatten(error));
    }

    /// <summary>Ключ ровно в 256 бит подходит.</summary>
    [Fact]
    public async Task ApplicationStartsWithTwoHundredFiftySixBitKey()
    {
        await using var app = application.WithWebHostBuilder(builder =>
            builder.UseSetting("Jwt:SigningKey", "0123456789abcdef0123456789abcdef"));

        using var client = app.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// Браузер с адреса клиента из настроек получает разрешение CORS и видит заголовки <c>X-Trace-Id</c> и
    /// <c>Retry-After</c>; без cookies.
    /// </summary>
    [Fact]
    public async Task ClientOriginIsAllowed()
    {
        using var client = application.CreateClient();

        using var response = await client.SendAsync(Preflight(TestSettings.ClientOrigin));

        Assert.True(response.IsSuccessStatusCode, $"Предварительный запрос отклонён: {(int)response.StatusCode}");
        Assert.Equal(TestSettings.ClientOrigin, Header(response, "Access-Control-Allow-Origin"));
        Assert.Contains("POST", Header(response, "Access-Control-Allow-Methods"));
        Assert.Contains("authorization", Header(response, "Access-Control-Allow-Headers")!.ToLowerInvariant());
        Assert.Null(Header(response, "Access-Control-Allow-Credentials"));

        using var simple = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me");
        simple.Headers.Add("Origin", TestSettings.ClientOrigin);
        using var actual = await client.SendAsync(simple);
        Assert.Equal(TestSettings.ClientOrigin, Header(actual, "Access-Control-Allow-Origin"));
        var exposed = Header(actual, "Access-Control-Expose-Headers")!.ToLowerInvariant();
        Assert.Contains("x-trace-id", exposed);
        Assert.Contains("retry-after", exposed);
    }

    /// <summary>Чужой адрес разрешения CORS не получает.</summary>
    [Fact]
    public async Task OtherOriginIsNotAllowed()
    {
        using var client = application.CreateClient();

        using var response = await client.SendAsync(Preflight("https://evil.example"));

        Assert.Null(Header(response, "Access-Control-Allow-Origin"));
    }

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/auth/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        return request;
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : null;
}
