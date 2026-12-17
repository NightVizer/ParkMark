using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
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

    /// <summary>Попытки сверх лимита отклоняются до сценария.</summary>
    [Theory]
    [InlineData("/api/v1/auth/login", """{"login":"EMP001","password":"Wrong#Pass1"}""")]
    [InlineData("/api/v1/auth/identify", """{"employeeId":"EMP001"}""")]
    public async Task AttemptOverTheLimitIsTooManyRequests(string path, string body)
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
                Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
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
            Task.FromResult(ScenarioResult.Fail(CoordinationErrorCodes.WrongCurrentPassword)));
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
