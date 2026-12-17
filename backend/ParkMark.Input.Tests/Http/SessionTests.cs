using System.Net;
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
            password = TestSessions.Password,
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
        await client.RegisterAsync("EMP004");

        using var response = await PostRegisterAsync(client, "EMP004");

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "employee_already_registered");
    }

    /// <summary>
    /// ID сотрудника из тела нет в списке — ошибка ввода <c>400 employee_not_found</c>, учётная запись не создаётся.
    /// </summary>
    [Fact]
    public async Task RegistrationOfUnknownEmployeeIsBadRequest()
    {
        using var client = App.CreateClient();

        using var response = await PostRegisterAsync(client, "NOBODY");

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "employee_not_found");
        Assert.Null(problem.Errors);
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = "NOBODY", password = TestSessions.Password });
        await ApiProblemAssert.ReadAsync(login, HttpStatusCode.Unauthorized, "invalid_credentials");
    }

    /// <summary>Вход по ID сотрудника — <c>200</c> с профилем и парой токенов.</summary>
    [Fact]
    public async Task LoginReturnsProfileAndTokenPair()
    {
        using var client = App.CreateClient();
        await client.RegisterAsync("EMP005");

        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = "EMP005", password = TestSessions.Password });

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
        await client.RegisterAsync("EMP006");

        using var wrongPassword = await client.PostAsJsonAsync(
            "/api/v1/auth/login", new { login = "EMP006", password = "Wrong#Pass1" });
        using var unknownLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login", new { login = "NOBODY", password = TestSessions.Password });

        var first = await ApiProblemAssert.ReadAsync(wrongPassword, HttpStatusCode.Unauthorized, "invalid_credentials");
        var second = await ApiProblemAssert.ReadAsync(unknownLogin, HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.Equal(first with { TraceId = "" }, second with { TraceId = "" });
    }

    /// <summary>С access-токеном <c>GET /me</c> отдаёт свой профиль с ролью и метками.</summary>
    [Fact]
    public async Task AccessTokenOpensOwnProfile()
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("ADM002");

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/me", auth.AccessToken());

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
        var auth = await client.RegisterAsync("EMP007");

        using var noToken = await client.GetAsync("/api/v1/me");
        using var garbage = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/me", "not-a-jwt");
        using var forged = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/me", WithAdminRole(auth.AccessToken()));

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
        var token = (await client.RegisterAsync("EMP008")).AccessToken();

        App.Time.Advance(TimeSpan.FromMinutes(14));
        using var fresh = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/me", token);
        App.Time.Advance(TimeSpan.FromMinutes(2));
        using var expired = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/me", token);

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
        var auth = await client.RegisterAsync("EMP009");
        var refreshToken = auth["tokens"]!["refreshToken"]!.GetValue<string>();
        App.Time.Advance(TimeSpan.FromMinutes(20));

        using var refreshed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        using var reused = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var pair = JsonNode.Parse(await refreshed.Content.ReadAsStringAsync())!;
        AssertTokenPair(pair);
        Assert.NotEqual(refreshToken, pair["refreshToken"]!.GetValue<string>());
        using var profile = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/me", pair["accessToken"]!.GetValue<string>());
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
        var auth = await client.RegisterAsync("EMP010");
        var userId = Guid.Parse(auth["profile"]!["id"]!.GetValue<string>());
        var refreshToken = auth["tokens"]!["refreshToken"]!.GetValue<string>();
        await SubscribeAsync(userId, "https://push.example/this-device");
        await SubscribeAsync(userId, "https://push.example/other-device");

        using var logout = await client.SendWithTokenAsync(HttpMethod.Post, "/api/v1/auth/logout", auth.AccessToken(),
            new { refreshToken, pushEndpoint = "https://push.example/this-device" });
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Empty(await logout.Content.ReadAsByteArrayAsync());
        await ApiProblemAssert.ReadAsync(refresh, HttpStatusCode.Unauthorized, "invalid_refresh_token");
        var active = await App.CallAsync<IPushSubscriptionRepository, IReadOnlyList<PushSubscription>>(
            subscriptions => subscriptions.GetActiveByUserIdAsync(userId));
        Assert.Equal(["https://push.example/other-device"], active.Select(subscription => subscription.Endpoint));
    }

    /// <summary>
    /// Выход после простоя: access-токен истёк, а refresh-токен действует — <c>204</c>, refresh-токен больше не
    /// обменивается, push-подписка этого устройства отозвана.
    /// </summary>
    [Fact]
    public async Task LogoutWithExpiredAccessTokenRevokesRefreshTokenAndDevicePush()
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP011");
        var userId = Guid.Parse(auth["profile"]!["id"]!.GetValue<string>());
        var refreshToken = auth["tokens"]!["refreshToken"]!.GetValue<string>();
        await SubscribeAsync(userId, "https://push.example/this-device");
        App.Time.Advance(TimeSpan.FromMinutes(16));

        using var logout = await client.SendWithTokenAsync(HttpMethod.Post, "/api/v1/auth/logout", auth.AccessToken(),
            new { refreshToken, pushEndpoint = "https://push.example/this-device" });
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        await ApiProblemAssert.ReadAsync(refresh, HttpStatusCode.Unauthorized, "invalid_refresh_token");
        Assert.Empty(await ActivePushEndpointsAsync(userId));
    }

    /// <summary>Выход без access-токена — <c>204</c> и тот же отзыв: сотрудник определяется по refresh-токену.</summary>
    [Fact]
    public async Task LogoutWithoutAccessTokenRevokesRefreshTokenAndDevicePush()
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP012");
        var userId = Guid.Parse(auth["profile"]!["id"]!.GetValue<string>());
        var refreshToken = auth["tokens"]!["refreshToken"]!.GetValue<string>();
        await SubscribeAsync(userId, "https://push.example/this-device");

        using var logout = await client.PostAsJsonAsync(
            "/api/v1/auth/logout", new { refreshToken, pushEndpoint = "https://push.example/this-device" });
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Empty(await logout.Content.ReadAsByteArrayAsync());
        await ApiProblemAssert.ReadAsync(refresh, HttpStatusCode.Unauthorized, "invalid_refresh_token");
        Assert.Empty(await ActivePushEndpointsAsync(userId));
    }

    /// <summary>
    /// Выход с действующим access-токеном другого сотрудника — <c>204</c>, но чужой refresh-токен и чужая
    /// push-подписка не отзываются.
    /// </summary>
    [Fact]
    public async Task LogoutWithAnotherUsersAccessTokenRevokesNothing()
    {
        using var client = App.CreateClient();
        var caller = await client.RegisterAsync("EMP013");
        var owner = await client.RegisterAsync("EMP014");
        var ownerId = Guid.Parse(owner["profile"]!["id"]!.GetValue<string>());
        var refreshToken = owner["tokens"]!["refreshToken"]!.GetValue<string>();
        await SubscribeAsync(ownerId, "https://push.example/owner-device");

        using var logout = await client.SendWithTokenAsync(HttpMethod.Post, "/api/v1/auth/logout", caller.AccessToken(),
            new { refreshToken, pushEndpoint = "https://push.example/owner-device" });
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        Assert.Equal(["https://push.example/owner-device"], await ActivePushEndpointsAsync(ownerId));
    }

    /// <summary>Выход с неизвестным refresh-токеном — тот же пустой <c>204</c>: ответ ничего не раскрывает.</summary>
    [Fact]
    public async Task LogoutWithUnknownRefreshTokenIsNoContent()
    {
        using var client = App.CreateClient();

        using var logout = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = "no-such-token" });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Empty(await logout.Content.ReadAsByteArrayAsync());
    }

    /// <summary>
    /// Повтор только что заменённого refresh-токена (оборванный ответ, вторая вкладка) — <c>401 invalid_refresh_token</c>,
    /// но пара из первой ротации продолжает работать, а в журнале событие повтора в окне терпимости.
    /// </summary>
    [Fact]
    public async Task ReplayOfJustReplacedRefreshTokenKeepsNewPair()
    {
        using var client = App.CreateClient();
        var refreshToken = (await client.RegisterAsync("EMP015"))["tokens"]!["refreshToken"]!.GetValue<string>();
        using var refreshed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        var pair = JsonNode.Parse(await refreshed.Content.ReadAsStringAsync())!;
        App.Time.Advance(TimeSpan.FromSeconds(10));

        using var replay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        using var next = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh", new { refreshToken = pair["refreshToken"]!.GetValue<string>() });

        await ApiProblemAssert.ReadAsync(replay, HttpStatusCode.Unauthorized, "invalid_refresh_token");
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        Assert.NotEmpty(App.Log.WithCode("sessions.replaced-token-reused-in-grace"));
        Assert.Empty(App.Log.WithCode("sessions.replaced-token-reused"));
    }

    /// <summary>
    /// Повтор refresh-токена, заменённого раньше окна терпимости (по умолчанию 30 секунд), — признак кражи: <c>401</c>, и пара из первой
    /// ротации тоже отозвана.
    /// </summary>
    [Fact]
    public async Task ReplayOfLongReplacedRefreshTokenRevokesAllSessions()
    {
        using var client = App.CreateClient();
        var refreshToken = (await client.RegisterAsync("EMP016"))["tokens"]!["refreshToken"]!.GetValue<string>();
        using var refreshed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        var pair = JsonNode.Parse(await refreshed.Content.ReadAsStringAsync())!;
        App.Time.Advance(TimeSpan.FromSeconds(31));

        using var replay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        using var next = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh", new { refreshToken = pair["refreshToken"]!.GetValue<string>() });

        await ApiProblemAssert.ReadAsync(replay, HttpStatusCode.Unauthorized, "invalid_refresh_token");
        await ApiProblemAssert.ReadAsync(next, HttpStatusCode.Unauthorized, "invalid_refresh_token");
        Assert.NotEmpty(App.Log.WithCode("sessions.replaced-token-reused"));
    }

    private async Task<IReadOnlyList<string>> ActivePushEndpointsAsync(Guid userId) =>
        (await App.CallAsync<IPushSubscriptionRepository, IReadOnlyList<PushSubscription>>(
            subscriptions => subscriptions.GetActiveByUserIdAsync(userId)))
        .Select(subscription => subscription.Endpoint ?? "")
        .ToArray();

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
            pair["accessTokenExpiresAt"]!.GetTime());
    }

    private static Task<HttpResponseMessage> PostRegisterAsync(HttpClient client, string employeeId) =>
        client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            employeeId,
            password = TestSessions.Password,
            firstName = "Тест",
            lastName = "Тестов"
        });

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
