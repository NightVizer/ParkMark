using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ParkMark.Coordination;
using ParkMark.Coordination.Notifications;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Регистрация, вход, обмен и выход из сеанса через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class SessionTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string Password = "Secret#Pass1";

    private InputTestApplication? _app;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public async Task InitializeAsync() => _app = await InputTestApplication.StartAsync(database);

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Регистрация — <c>201</c>: профиль с логином, равным ID сотрудника, ролью из списка сотрудников строкой и парой
    /// токенов; access-токен живёт 15 минут по часам приложения.
    /// </summary>
    [Theory]
    [InlineData("EMP003", "Employee")]
    [InlineData("ADM001", "Admin")]
    public async Task RegistrationReturnsProfileAndTokenPair(string employeeId, string role)
    {
        using var client = App.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            employeeId,
            password = Password,
            firstName = "Иван",
            lastName = "Петров",
            middleName = (string?)null
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        var profile = body["profile"]!;
        Assert.True(Guid.TryParse(profile["id"]!.GetValue<string>(), out _));
        Assert.Equal(employeeId, profile["employeeId"]!.GetValue<string>());
        Assert.Equal(employeeId, profile["login"]!.GetValue<string>());
        Assert.Equal("Иван", profile["firstName"]!.GetValue<string>());
        Assert.Equal("Петров", profile["lastName"]!.GetValue<string>());
        Assert.Null(profile["middleName"]);
        Assert.Equal(role, profile["role"]!.GetValue<string>());
        Assert.Empty(profile["tags"]!.AsArray());
        AssertTokenPair(body["tokens"]!);
    }

    /// <summary>Повторная регистрация того же сотрудника — <c>409 employee_already_registered</c>.</summary>
    [Fact]
    public async Task RepeatedRegistrationIsConflict()
    {
        using var client = App.CreateClient();
        await RegisterAsync(client, "EMP004");

        using var response = await PostRegisterAsync(client, "EMP004");

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "employee_already_registered");
    }

    /// <summary>Вход по ID сотрудника — <c>200</c> с профилем и парой токенов.</summary>
    [Fact]
    public async Task LoginReturnsProfileAndTokenPair()
    {
        using var client = App.CreateClient();
        await RegisterAsync(client, "EMP005");

        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = "EMP005", password = Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.Equal("EMP005", body["profile"]!["login"]!.GetValue<string>());
        Assert.Equal("Employee", body["profile"]!["role"]!.GetValue<string>());
        AssertTokenPair(body["tokens"]!);
    }

    /// <summary>Неверный пароль и неизвестный логин дают один и тот же ответ <c>401 invalid_credentials</c>.</summary>
    [Fact]
    public async Task WrongPasswordAndUnknownLoginLookTheSame()
    {
        using var client = App.CreateClient();
        await RegisterAsync(client, "EMP006");

        using var wrongPassword = await client.PostAsJsonAsync(
            "/api/v1/auth/login", new { login = "EMP006", password = "Wrong#Pass1" });
        using var unknownLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login", new { login = "NOBODY", password = Password });

        var first = await ApiProblemAssert.ReadAsync(wrongPassword, HttpStatusCode.Unauthorized, "invalid_credentials");
        var second = await ApiProblemAssert.ReadAsync(unknownLogin, HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.Equal(first with { TraceId = "" }, second with { TraceId = "" });
    }

    /// <summary>С access-токеном <c>GET /me</c> отдаёт свой профиль с ролью и метками.</summary>
    [Fact]
    public async Task AccessTokenOpensOwnProfile()
    {
        using var client = App.CreateClient();
        var auth = await RegisterAsync(client, "ADM002");

        using var response = await SendAsync(client, HttpMethod.Get, "/api/v1/me", AccessToken(auth));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.Equal(auth["profile"]!["id"]!.GetValue<string>(), profile["id"]!.GetValue<string>());
        Assert.Equal("ADM002", profile["employeeId"]!.GetValue<string>());
        Assert.Equal("Admin", profile["role"]!.GetValue<string>());
        Assert.Empty(profile["tags"]!.AsArray());
    }

    /// <summary>Без токена, с неверной схемой или с поддельной подписью — <c>401 unauthenticated</c> в формате ApiProblem.</summary>
    [Fact]
    public async Task MissingOrForgedTokenIsUnauthenticated()
    {
        using var client = App.CreateClient();
        var auth = await RegisterAsync(client, "EMP007");

        using var noToken = await client.GetAsync("/api/v1/me");
        using var garbage = await SendAsync(client, HttpMethod.Get, "/api/v1/me", "not-a-jwt");
        using var forged = await SendAsync(client, HttpMethod.Get, "/api/v1/me", WithAdminRole(AccessToken(auth)));

        foreach (var response in new[] { noToken, garbage, forged })
        {
            await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "unauthenticated");
            var challenge = Assert.Single(response.Headers.WwwAuthenticate);
            Assert.Equal("Bearer", challenge.Scheme);
            Assert.DoesNotContain("error_description", challenge.Parameter ?? string.Empty);
        }
    }

    /// <summary>
    /// Срок access-токена считается по часам приложения без допуска: через 14 минут токен работает, через 16 —
    /// <c>401 unauthenticated</c>.
    /// </summary>
    [Fact]
    public async Task AccessTokenExpiresAfterFifteenMinutesOfApplicationTime()
    {
        using var client = App.CreateClient();
        var token = AccessToken(await RegisterAsync(client, "EMP008"));

        App.Time.Advance(TimeSpan.FromMinutes(14));
        using var fresh = await SendAsync(client, HttpMethod.Get, "/api/v1/me", token);
        App.Time.Advance(TimeSpan.FromMinutes(2));
        using var expired = await SendAsync(client, HttpMethod.Get, "/api/v1/me", token);

        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        await ApiProblemAssert.ReadAsync(expired, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    /// <summary>
    /// Refresh-токен меняется на новую пару, с новым access-токеном профиль открывается, а уже обменянный
    /// refresh-токен — <c>401 invalid_refresh_token</c>.
    /// </summary>
    [Fact]
    public async Task RefreshTokenIsExchangedOnce()
    {
        using var client = App.CreateClient();
        var auth = await RegisterAsync(client, "EMP009");
        var refreshToken = auth["tokens"]!["refreshToken"]!.GetValue<string>();
        App.Time.Advance(TimeSpan.FromMinutes(20));

        using var refreshed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        using var reused = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var pair = JsonNode.Parse(await refreshed.Content.ReadAsStringAsync())!;
        AssertTokenPair(pair);
        Assert.NotEqual(refreshToken, pair["refreshToken"]!.GetValue<string>());
        using var profile = await SendAsync(client, HttpMethod.Get, "/api/v1/me", pair["accessToken"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        await ApiProblemAssert.ReadAsync(reused, HttpStatusCode.Unauthorized, "invalid_refresh_token");
    }

    /// <summary>
    /// Выход — <c>204</c>: refresh-токен больше не обменивается, push-подписка этого устройства отозвана, а подписка
    /// другого устройства остаётся.
    /// </summary>
    [Fact]
    public async Task LogoutRevokesRefreshTokenAndDevicePush()
    {
        using var client = App.CreateClient();
        var auth = await RegisterAsync(client, "EMP010");
        var userId = Guid.Parse(auth["profile"]!["id"]!.GetValue<string>());
        var refreshToken = auth["tokens"]!["refreshToken"]!.GetValue<string>();
        await SubscribeAsync(userId, "https://push.example/this-device");
        await SubscribeAsync(userId, "https://push.example/other-device");

        using var logout = await SendAsync(client, HttpMethod.Post, "/api/v1/auth/logout", AccessToken(auth),
            new { refreshToken, pushEndpoint = "https://push.example/this-device" });
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Empty(await logout.Content.ReadAsByteArrayAsync());
        await ApiProblemAssert.ReadAsync(refresh, HttpStatusCode.Unauthorized, "invalid_refresh_token");
        var active = await App.CallAsync<IPushSubscriptionRepository, IReadOnlyList<PushSubscription>>(
            subscriptions => subscriptions.GetActiveByUserIdAsync(userId));
        Assert.Equal(["https://push.example/other-device"], active.Select(subscription => subscription.Endpoint));
    }

    /// <summary>Выход без access-токена — <c>401 unauthenticated</c>, refresh-токен продолжает работать.</summary>
    [Fact]
    public async Task LogoutRequiresAccessToken()
    {
        using var client = App.CreateClient();
        var refreshToken = (await RegisterAsync(client, "EMP011"))["tokens"]!["refreshToken"]!.GetValue<string>();

        using var logout = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken });
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        await ApiProblemAssert.ReadAsync(logout, HttpStatusCode.Unauthorized, "unauthenticated");
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    private async Task SubscribeAsync(Guid userId, string endpoint)
    {
        var result = await App.CallAsync<INotificationCoordinator, ScenarioResult>(notifications =>
            notifications.SubscribeAsync(userId, new PushSubscriptionCommand(endpoint, "p256dh", "auth"), CancellationToken.None));
        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
    }

    private void AssertTokenPair(JsonNode pair)
    {
        Assert.False(string.IsNullOrWhiteSpace(pair["accessToken"]!.GetValue<string>()));
        Assert.False(string.IsNullOrWhiteSpace(pair["refreshToken"]!.GetValue<string>()));
        Assert.Equal(
            App.Time.GetUtcNow().AddMinutes(15),
            DateTimeOffset.Parse(pair["accessTokenExpiresAt"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture));
    }

    private static string AccessToken(JsonNode auth) => auth["tokens"]!["accessToken"]!.GetValue<string>();

    private static Task<HttpResponseMessage> PostRegisterAsync(HttpClient client, string employeeId) =>
        client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            employeeId,
            password = Password,
            firstName = "Тест",
            lastName = "Тестов"
        });

    private static async Task<JsonNode> RegisterAsync(HttpClient client, string employeeId)
    {
        using var response = await PostRegisterAsync(client, employeeId);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Регистрация не прошла: {(int)response.StatusCode} {text}");
        return JsonNode.Parse(text)!;
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string path, string accessToken, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    /// <summary>Подделка: в полезной нагрузке роль заменена на Admin, подпись осталась от исходного токена.</summary>
    private static string WithAdminRole(string token)
    {
        var parts = token.Split('.');
        var payload = JsonNode.Parse(Base64UrlDecode(parts[1]))!.AsObject();
        payload["role"] = "Admin";
        parts[1] = Base64UrlEncode(Encoding.UTF8.GetBytes(payload.ToJsonString()));
        return string.Join('.', parts);
    }

    private static byte[] Base64UrlDecode(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '='));
    }

    private static string Base64UrlEncode(byte[] value) =>
        Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
