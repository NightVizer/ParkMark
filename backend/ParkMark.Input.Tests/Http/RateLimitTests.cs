using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// Перебор паролей, ID сотрудников и refresh-токенов упирается в ограничение частоты: N+1 попытка в окне —
/// <c>429 too_many_requests</c> с <c>Retry-After</c>, а сценарий не вызывается.
/// </summary>
public sealed class RateLimitTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    private const int Limit = 3;

    /// <summary>
    /// Попытки сверх лимита отклоняются до сценария. Попытки в пределах лимита получают отказ сценария: у
    /// «Проверить ID» неизвестный ID — <c>400 employee_not_found</c>.
    /// </summary>
    [Theory]
    [InlineData("/api/v1/auth/login", """{"login":"EMP001","password":"Wrong#Pass1"}""", HttpStatusCode.Unauthorized)]
    [InlineData("/api/v1/auth/identify", """{"employeeId":"EMP001"}""", HttpStatusCode.BadRequest)]
    public async Task AttemptOverTheLimitIsTooManyRequests(string path, string body, HttpStatusCode allowedStatus)
    {
        var (app, fake) = application.WithFake<IAccountCoordinator>(
            (method, _) => method.ReturnType == typeof(Task<ScenarioResult>)
                ? Task.FromResult(ScenarioResult.Fail(CoordinationErrorCodes.EmployeeNotFound))
                : Task.FromResult(ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.InvalidCredentials)));
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitLimit", $"{Limit}")))
        {
            using var client = limited.CreateClient();

            for (var attempt = 0; attempt < Limit; attempt++)
            {
                using var allowed = await PostAsync(client, path, body);
                Assert.Equal(allowedStatus, allowed.StatusCode);
            }

            using var rejected = await PostAsync(client, path, body);

            await ApiProblemAssert.ReadAsync(rejected, HttpStatusCode.TooManyRequests, "too_many_requests");
            var retryAfter = rejected.Headers.RetryAfter?.Delta;
            Assert.NotNull(retryAfter);
            Assert.InRange(retryAfter.Value, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
            Assert.Equal(Limit, fake.Calls.Count);
        }
    }

    /// <summary>Обмен refresh-токена тоже ограничен.</summary>
    [Fact]
    public async Task RefreshOverTheLimitIsTooManyRequests()
    {
        var (app, fake) = application.WithFake<ISessionCoordinator>((_, _) =>
            Task.FromResult(ScenarioResult<SessionUserView>.Fail(CoordinationErrorCodes.InvalidRefreshToken)));
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitLimit", $"{Limit}")))
        {
            using var client = limited.CreateClient();

            for (var attempt = 0; attempt < Limit; attempt++)
            {
                using var allowed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "stolen" });
                await ApiProblemAssert.ReadAsync(allowed, HttpStatusCode.Unauthorized, "invalid_refresh_token");
            }

            using var rejected = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "stolen" });

            await ApiProblemAssert.ReadAsync(rejected, HttpStatusCode.TooManyRequests, "too_many_requests");
            Assert.NotNull(rejected.Headers.RetryAfter?.Delta);
            Assert.Equal(Limit, fake.Calls.Count);
        }
    }

    /// <summary>
    /// Обмен refresh-токена считается по самому токену, а не по IP: обмены разных токенов с одного адреса не делят
    /// лимит, а повторы одного токена сверх лимита — <c>429</c> с <c>Retry-After</c>.
    /// </summary>
    [Fact]
    public async Task RefreshIsCountedPerRefreshTokenNotPerAddress()
    {
        var (app, fake) = application.WithFake<ISessionCoordinator>((_, _) =>
            Task.FromResult(ScenarioResult<SessionUserView>.Fail(CoordinationErrorCodes.InvalidRefreshToken)));
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitLimit", $"{Limit}")))
        {
            using var client = limited.CreateClient();
            for (var attempt = 0; attempt < Limit; attempt++)
            {
                using var allowed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "first-device" });
                await ApiProblemAssert.ReadAsync(allowed, HttpStatusCode.Unauthorized, "invalid_refresh_token");
            }

            using var otherToken = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "second-device" });
            using var sameToken = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "first-device" });

            await ApiProblemAssert.ReadAsync(otherToken, HttpStatusCode.Unauthorized, "invalid_refresh_token");
            await ApiProblemAssert.ReadAsync(sameToken, HttpStatusCode.TooManyRequests, "too_many_requests");
            Assert.NotNull(sameToken.Headers.RetryAfter?.Delta);
            Assert.Equal(Limit + 1, fake.Calls.Count);
        }
    }

    /// <summary>
    /// Выход тоже под ограничением частоты <c>auth</c> и, как прочие открытые операции, считается по IP: выход с
    /// другим refresh-токеном с того же адреса сверх лимита — <c>429</c>, сценарий не вызывается.
    /// </summary>
    [Fact]
    public async Task LogoutOverTheLimitIsTooManyRequests()
    {
        var (app, fake) = application.WithFake<ISessionCoordinator>((_, _) => Task.CompletedTask);
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitLimit", $"{Limit}")))
        {
            using var client = limited.CreateClient();
            for (var attempt = 0; attempt < Limit; attempt++)
            {
                using var allowed = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = $"device-{attempt}" });
                Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
            }

            using var rejected = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = "other-device" });

            await ApiProblemAssert.ReadAsync(rejected, HttpStatusCode.TooManyRequests, "too_many_requests");
            Assert.NotNull(rejected.Headers.RetryAfter?.Delta);
            Assert.Equal(Limit, fake.Calls.Count);
        }
    }

    /// <summary>
    /// Обмены с разными refresh-токенами с одного адреса ограничены общим пределом адреса
    /// «RateLimiting:RefreshAddressPermitLimit»: перебор случайных токенов не проходит без ограничения.
    /// </summary>
    [Fact]
    public async Task RefreshWithManyTokensFromOneAddressHitsTheAddressLimit()
    {
        var (app, fake) = application.WithFake<ISessionCoordinator>((_, _) =>
            Task.FromResult(ScenarioResult<SessionUserView>.Fail(CoordinationErrorCodes.InvalidRefreshToken)));
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder
            .UseSetting("RateLimiting:PermitLimit", $"{Limit}")
            .UseSetting("RateLimiting:RefreshAddressPermitLimit", "5")))
        {
            using var client = limited.CreateClient();
            for (var attempt = 0; attempt < 5; attempt++)
            {
                using var allowed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = $"random-{attempt}" });
                await ApiProblemAssert.ReadAsync(allowed, HttpStatusCode.Unauthorized, "invalid_refresh_token");
            }

            using var rejected = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "random-5" });

            await ApiProblemAssert.ReadAsync(rejected, HttpStatusCode.TooManyRequests, "too_many_requests");
            Assert.NotNull(rejected.Headers.RetryAfter?.Delta);
            Assert.Equal(5, fake.Calls.Count);
        }
    }

    /// <summary>
    /// Ключ лимита — тот же токен, что получит операция: при повторе поля «refreshToken» в теле берётся последнее
    /// значение, как при привязке модели. Исчерпанный токен нельзя спрятать за первым полем с другим значением.
    /// </summary>
    [Fact]
    public async Task DuplicateRefreshTokenFieldDoesNotBypassTheLimit()
    {
        var (app, _) = application.WithFake<ISessionCoordinator>((_, _) =>
            Task.FromResult(ScenarioResult<SessionUserView>.Fail(CoordinationErrorCodes.InvalidRefreshToken)));
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitLimit", $"{Limit}")))
        {
            using var client = limited.CreateClient();
            for (var attempt = 0; attempt < Limit; attempt++)
            {
                using var allowed = await PostAsync(client, "/api/v1/auth/refresh", """{"refreshToken":"stolen"}""");
                await ApiProblemAssert.ReadAsync(allowed, HttpStatusCode.Unauthorized, "invalid_refresh_token");
            }

            using var rejected = await PostAsync(
                client, "/api/v1/auth/refresh", """{"refreshToken":"decoy","refreshToken":"stolen"}""");

            await ApiProblemAssert.ReadAsync(rejected, HttpStatusCode.TooManyRequests, "too_many_requests");
        }
    }

    /// <summary>
    /// За доверенным прокси (адрес или сеть из настроек) лимит считается по адресу клиента из <c>X-Forwarded-For</c>:
    /// исчерпавший попытки клиент получает <c>429</c>, а другой клиент за тем же прокси — нет.
    /// </summary>
    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", ProxyAddress)]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "10.0.0.0/24")]
    public async Task BehindTrustedProxyClientAddressComesFromForwardedFor(string key, string value)
    {
        var (app, limited) = BehindProxy(builder => builder.UseSetting(key, value));
        await using var parent = app;

        var statuses = await LoginStatusesAsync(limited, "203.0.113.1", "203.0.113.1", "203.0.113.1", "203.0.113.1", "203.0.113.2");

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[Limit]);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, statuses[Limit + 1]);
    }

    /// <summary>Без списка доверенных прокси подменённый <c>X-Forwarded-For</c> не меняет ключ лимита.</summary>
    [Fact]
    public async Task WithoutTrustedProxiesForwardedForIsIgnored()
    {
        var (app, limited) = BehindProxy(_ => { });
        await using var parent = app;

        var statuses = await LoginStatusesAsync(limited, "203.0.113.1", "203.0.113.2", "203.0.113.3", "203.0.113.4");

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[Limit]);
    }

    /// <summary>Длина окна читается из настройки «RateLimiting:Window»: <c>Retry-After</c> не длиннее окна.</summary>
    [Fact]
    public async Task WindowIsReadFromSettings()
    {
        var (app, _) = application.WithFake<IAccountCoordinator>((_, _) =>
            Task.FromResult(ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.InvalidCredentials)));
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder
            .UseSetting("RateLimiting:PermitLimit", "1")
            .UseSetting("RateLimiting:Window", "00:00:10")))
        {
            using var client = limited.CreateClient();
            using var allowed = await PostAsync(client, "/api/v1/auth/login", """{"login":"EMP001","password":"x"}""");
            using var rejected = await PostAsync(client, "/api/v1/auth/login", """{"login":"EMP001","password":"x"}""");

            Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
            Assert.InRange(rejected.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10));
        }
    }

    /// <summary>Счётчик у каждой операции свой: исчерпанный вход не мешает проверке ID.</summary>
    [Fact]
    public async Task OperationsAreCountedSeparately()
    {
        var (app, _) = application.WithFake<IAccountCoordinator>(
            (method, _) => method.ReturnType == typeof(Task<ScenarioResult>)
                ? Task.FromResult(ScenarioResult.Ok())
                : Task.FromResult(ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.InvalidCredentials)));
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitLimit", "1")))
        {
            using var client = limited.CreateClient();
            using var login = await PostAsync(client, "/api/v1/auth/login", """{"login":"EMP001","password":"x"}""");
            using var loginAgain = await PostAsync(client, "/api/v1/auth/login", """{"login":"EMP001","password":"x"}""");

            using var identify = await PostAsync(client, "/api/v1/auth/identify", """{"employeeId":"EMP001"}""");

            Assert.Equal(HttpStatusCode.TooManyRequests, loginAgain.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, identify.StatusCode);
        }
    }

    /// <summary>
    /// Открытые операции считаются по IP, даже если в запросе есть access-токен: токены разных пользователей не дают
    /// лишних попыток входа.
    /// </summary>
    [Fact]
    public async Task AccessTokensDoNotMultiplyAnonymousAttempts()
    {
        var (app, _) = application.WithFake<IAccountCoordinator>((_, _) =>
            Task.FromResult(ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.InvalidCredentials)));
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitLimit", $"{Limit}")))
        {
            var statuses = new List<HttpStatusCode>();
            for (var attempt = 0; attempt <= Limit; attempt++)
            {
                using var client = limited.CreateAuthorizedClient();
                using var response = await PostAsync(client, "/api/v1/auth/login", """{"login":"EMP001","password":"x"}""");
                statuses.Add(response.StatusCode);
            }

            Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
        }
    }

    /// <summary>
    /// Смена пароля ограничена по пользователю: исчерпавший попытки получает <c>429</c> с <c>Retry-After</c>, а другой
    /// пользователь с того же IP — нет.
    /// </summary>
    [Fact]
    public async Task PasswordChangeIsLimitedPerUser()
    {
        var (app, fake) = application.WithFake<IAccountCoordinator>((_, _) =>
            Task.FromResult(ScenarioResult<SessionUserView>.Fail(CoordinationErrorCodes.WrongCurrentPassword)));
        await using (app)
        await using (var limited = app.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitLimit", $"{Limit}")))
        {
            using var first = limited.CreateAuthorizedClient();
            using var second = limited.CreateAuthorizedClient();
            const string body = """{"currentPassword":"Wrong#Pass1","newPassword":"Fresh#Pass2","refreshToken":"token"}""";

            for (var attempt = 0; attempt < Limit; attempt++)
            {
                using var allowed = await PutAsync(first, "/api/v1/me/password", body);
                await ApiProblemAssert.ReadAsync(allowed, HttpStatusCode.BadRequest, "wrong_current_password");
            }

            using var rejected = await PutAsync(first, "/api/v1/me/password", body);
            using var otherUser = await PutAsync(second, "/api/v1/me/password", body);

            await ApiProblemAssert.ReadAsync(rejected, HttpStatusCode.TooManyRequests, "too_many_requests");
            Assert.NotNull(rejected.Headers.RetryAfter?.Delta);
            await ApiProblemAssert.ReadAsync(otherUser, HttpStatusCode.BadRequest, "wrong_current_password");
            Assert.Equal(Limit + 1, fake.Calls.Count);
        }
    }

    private const string ProxyAddress = "10.0.0.5";

    /// <summary>
    /// Приложение, к которому все запросы приходят с адреса прокси <see cref="ProxyAddress"/>, с лимитом
    /// <see cref="Limit"/> и подделкой входа. <c>App</c> — родитель: его освобождение освобождает и <c>Limited</c>.
    /// </summary>
    private (WebApplicationFactory<Program> App, WebApplicationFactory<Program> Limited) BehindProxy(
        Action<IWebHostBuilder> configure)
    {
        var (app, _) = application.WithFake<IAccountCoordinator>((_, _) =>
            Task.FromResult(ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.InvalidCredentials)));
        var limited = app.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:PermitLimit", $"{Limit}");
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IStartupFilter>(new RemoteAddressStartupFilter(IPAddress.Parse(ProxyAddress))));
            configure(builder);
        });
        return (app, limited);
    }

    /// <summary>Попытки входа подряд, каждая с указанным адресом клиента в <c>X-Forwarded-For</c>.</summary>
    private static async Task<HttpStatusCode[]> LoginStatusesAsync(
        WebApplicationFactory<Program> app,
        params string[] forwardedFor)
    {
        using var client = app.CreateClient();
        var statuses = new List<HttpStatusCode>();
        foreach (var address in forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
            {
                Content = new StringContent("""{"login":"EMP001","password":"x"}""", System.Text.Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-Forwarded-For", address);
            using var response = await client.SendAsync(request);
            statuses.Add(response.StatusCode);
        }

        return [.. statuses];
    }

    /// <summary>Подставляет адрес соединения, как будто запрос пришёл с прокси: TestServer адреса не задаёт.</summary>
    private sealed class RemoteAddressStartupFilter(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, nextMiddleware) =>
            {
                http.Connection.RemoteIpAddress = address;
                return nextMiddleware(http);
            });
            next(app);
        };
    }

    private static async Task<HttpResponseMessage> PutAsync(HttpClient client, string path, string body)
    {
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        return await client.PutAsync(path, content);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string body)
    {
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        return await client.PostAsync(path, content);
    }
}
