using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Input.Security;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Смена пароля, логина и своих меток через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ProfileTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string NewPassword = "Fresh#Pass2";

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
    /// Смена пароля — <c>200</c>: новый access-токен на 15 минут и прежний refresh-токен. Текущий сеанс продолжает
    /// обмен токенов, другой сеанс получает <c>401 invalid_refresh_token</c>, вход идёт по новому паролю.
    /// </summary>
    [Fact]
    public async Task PasswordChangeKeepsCurrentSessionAndClosesOthers()
    {
        using var client = App.CreateClient();
        var current = await client.RegisterAsync("EMP001");
        var other = await client.LoginAsync("EMP001");

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/password", current.AccessToken(), new
        {
            currentPassword = TestSessions.Password,
            newPassword = NewPassword,
            refreshToken = current.RefreshToken()
        });

        var pair = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(current.RefreshToken(), pair["refreshToken"]!.GetValue<string>());
        Assert.Equal(App.Time.GetUtcNow().AddMinutes(15),
            pair["accessTokenExpiresAt"]!.GetTime());
        using var profile = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/me", pair["accessToken"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);

        using var currentRefresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = current.RefreshToken() });
        using var otherRefresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = other.RefreshToken() });
        Assert.Equal(HttpStatusCode.OK, currentRefresh.StatusCode);
        await ApiProblemAssert.ReadAsync(otherRefresh, HttpStatusCode.Unauthorized, "invalid_refresh_token");

        using var oldPassword = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = "EMP001", password = TestSessions.Password });
        await ApiProblemAssert.ReadAsync(oldPassword, HttpStatusCode.Unauthorized, "invalid_credentials");
        await client.LoginAsync("EMP001", NewPassword);
    }

    [Fact]
    public async Task PasswordChangeWithReplacedRefreshKeepsPasswordAndCurrentSession()
    {
        using var client = App.CreateClient();
        var old = await client.RegisterAsync("EMP001");
        using var rotated = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = old.RefreshToken() });
        var current = await rotated.ReadJsonAsync(HttpStatusCode.OK);
        var accessToken = current["accessToken"]!.GetValue<string>();
        var refreshToken = current["refreshToken"]!.GetValue<string>();

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/password", accessToken, new
        {
            currentPassword = TestSessions.Password,
            newPassword = NewPassword,
            refreshToken = old.RefreshToken()
        });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "invalid_refresh_token");
        await client.LoginAsync("EMP001");
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    /// <summary>Неверный текущий пароль — <c>400 wrong_current_password</c>, пароль не меняется, сеансы живы.</summary>
    [Fact]
    public async Task WrongCurrentPasswordKeepsPasswordAndSessions()
    {
        using var client = App.CreateClient();
        var current = await client.RegisterAsync("EMP002");
        var other = await client.LoginAsync("EMP002");

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/password", current.AccessToken(), new
        {
            currentPassword = "Wrong#Pass1",
            newPassword = NewPassword,
            refreshToken = current.RefreshToken()
        });

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "wrong_current_password");
        Assert.Null(problem.Errors);
        using var otherRefresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = other.RefreshToken() });
        Assert.Equal(HttpStatusCode.OK, otherRefresh.StatusCode);
        await client.LoginAsync("EMP002");
    }

    /// <summary>
    /// Роль нового access-токена после смены пароля берётся из БД, а не из токена запроса: разжалованный
    /// администратор с живым токеном <c>Admin</c> получает <c>Employee</c>, сотрудник, повышенный до администратора, с
    /// токеном <c>Employee</c> — <c>Admin</c> и сразу проходит политику администратора.
    /// </summary>
    [Theory]
    [InlineData("EMP010", UserRole.Admin, UserRole.Employee, HttpStatusCode.Forbidden)]
    [InlineData("ADM001", UserRole.Employee, UserRole.Admin, HttpStatusCode.OK)]
    public async Task PasswordChangeIssuesRoleFromDatabase(
        string employeeId, UserRole roleInOldToken, UserRole expectedRole, HttpStatusCode adminStatus)
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync(employeeId);
        var staleToken = App.Services.GetRequiredService<IAccessTokenIssuer>().Issue(auth.UserId(), roleInOldToken).Value;

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/password", staleToken, new
        {
            currentPassword = TestSessions.Password,
            newPassword = NewPassword,
            refreshToken = auth.RefreshToken()
        });

        var newToken = (await response.ReadJsonAsync(HttpStatusCode.OK))["accessToken"]!.GetValue<string>();
        Assert.Equal(expectedRole.ToString(), TestAccessTokens.ReadPayload(newToken)["role"]!.GetValue<string>());
        using var admin = await client.SendWithTokenAsync(HttpMethod.Post, "/api/v1/admin/users/search", newToken, new { search = "EMP" });
        Assert.Equal(adminStatus, admin.StatusCode);
    }

    /// <summary>
    /// Новый пароль из одних пробелов — <c>400 validation_failed</c> с полем <c>newPassword</c>; пароль не меняется.
    /// Что координация не вызывается и какие значения пустые, проверяет <see cref="ValidationTests"/>.
    /// </summary>
    [Fact]
    public async Task BlankNewPasswordIsReportedByFieldAndKeepsPassword()
    {
        const string newPassword = " \t ";
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP011");

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/password", auth.AccessToken(), new
        {
            currentPassword = TestSessions.Password,
            newPassword,
            refreshToken = auth.RefreshToken()
        });

        var text = await response.Content.ReadAsStringAsync();
        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(["newPassword"], problem.Errors!.Keys);
        Assert.DoesNotContain(TestSessions.Password, text);
        await client.LoginAsync("EMP011");
    }

    /// <summary>Смена логина — <c>204</c>, после неё вход идёт по новому логину, и профиль показывает его.</summary>
    [Fact]
    public async Task LoginChangeLetsSignInWithTheNewLogin()
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP003");

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/login", auth.AccessToken(),
            new { newLogin = "ivanov7", currentPassword = TestSessions.Password });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
        var signedIn = await client.LoginAsync("ivanov7");
        Assert.Equal("ivanov7", signedIn["profile"]!["login"]!.GetValue<string>());
        Assert.Equal("EMP003", signedIn["profile"]!["employeeId"]!.GetValue<string>());
    }

    /// <summary>Логин другого пользователя — <c>409 login_taken</c>.</summary>
    [Fact]
    public async Task TakenLoginIsConflict()
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP004");
        await client.RegisterAsync("EMP005");

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/login", auth.AccessToken(),
            new { newLogin = "EMP005", currentPassword = TestSessions.Password });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "login_taken");
    }

    /// <summary>
    /// Логин неверного формата — <c>400 validation_failed</c>: короткий логин называется по полю, логин без цифры
    /// отклоняет координация. Введённое значение в ответ не попадает.
    /// </summary>
    [Theory]
    [InlineData("ab1", "newLogin")]
    [InlineData("onlyletters", null)]
    public async Task MalformedLoginIsValidationFailed(string newLogin, string? field)
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP006");

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/login", auth.AccessToken(),
            new { newLogin, currentPassword = TestSessions.Password });

        var text = await response.Content.ReadAsStringAsync();
        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        if (field is not null)
            Assert.Equal([field], problem.Errors!.Keys);
        Assert.DoesNotContain(newLogin, text);
        Assert.DoesNotContain(TestSessions.Password, text);
        await client.LoginAsync("EMP006");
    }

    /// <summary>Неверный текущий пароль при смене логина — <c>400 wrong_current_password</c>.</summary>
    [Fact]
    public async Task LoginChangeNeedsCurrentPassword()
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP007");

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/login", auth.AccessToken(),
            new { newLogin = "ivanov7", currentPassword = "Wrong#Pass1" });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "wrong_current_password");
    }

    /// <summary>
    /// Метка ставится и снимается — <c>204</c>, профиль показывает её имя строкой; повтор безопасен.
    /// </summary>
    [Theory]
    [InlineData("Disability")]
    [InlineData("ElectricVehicle")]
    public async Task OwnTagIsSetAndRemoved(string tag)
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP008")).AccessToken();

        using var set = await client.SendWithTokenAsync(HttpMethod.Put, $"/api/v1/me/tags/{tag}", token);
        using var setAgain = await client.SendWithTokenAsync(HttpMethod.Put, $"/api/v1/me/tags/{tag}", token);
        var tagged = await ProfileTagsAsync(client, token);
        using var removed = await client.SendWithTokenAsync(HttpMethod.Delete, $"/api/v1/me/tags/{tag}", token);
        using var removedAgain = await client.SendWithTokenAsync(HttpMethod.Delete, $"/api/v1/me/tags/{tag}", token);
        var untagged = await ProfileTagsAsync(client, token);

        Assert.All(new[] { set, setAgain, removed, removedAgain },
            response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
        Assert.Equal([tag], tagged);
        Assert.Empty(untagged);
    }

    /// <summary>Неизвестная метка в маршруте — <c>400 validation_failed</c> с полем <c>tag</c>.</summary>
    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task UnknownTagIsValidationFailed(string method)
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP009")).AccessToken();

        using var response = await client.SendWithTokenAsync(new HttpMethod(method), "/api/v1/me/tags/Rocket", token);

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(["tag"], problem.Errors!.Keys);
    }

    /// <summary>При действующей брони метку не поставить и не снять — <c>409 active_state</c>, профиль не меняется.</summary>
    [Fact]
    public async Task TagCannotChangeWhileBookingIsActive()
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP010");
        var token = auth.AccessToken();
        using var tagged = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/tags/Disability", token);
        Assert.Equal(HttpStatusCode.NoContent, tagged.StatusCode);
        await App.SeedAsync(services => services.GetRequiredService<IBookingRepository>()
            .AddAsync(new Booking(auth.UserId(), App.ParkingId, App.Time.GetUtcNow())));

        using var set = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/tags/ElectricVehicle", token);
        using var removed = await client.SendWithTokenAsync(HttpMethod.Delete, "/api/v1/me/tags/Disability", token);

        await ApiProblemAssert.ReadAsync(set, HttpStatusCode.Conflict, "active_state");
        await ApiProblemAssert.ReadAsync(removed, HttpStatusCode.Conflict, "active_state");
        Assert.Equal(["Disability"], await ProfileTagsAsync(client, token));
    }

    private static async Task<string[]> ProfileTagsAsync(HttpClient client, string token)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/me", token);
        var profile = await response.ReadJsonAsync(HttpStatusCode.OK);
        return profile["tags"]!.AsArray().Select(tag => tag!.GetValue<string>()).ToArray();
    }
}
