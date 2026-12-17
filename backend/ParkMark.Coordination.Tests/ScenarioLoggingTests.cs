using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Tests;

/// <summary>Проверяет технический журнал сценариев: операция и traceId есть, секретов нет, сбой вывода не мешает.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ScenarioLoggingTests(PostgresDatabase database)
{
    private const string Password = "Very#Secret7";

    /// <summary>Проверяет, что события сценария несут код операции и не содержат пароля.</summary>
    [Fact]
    public async Task RegistrationIsLoggedWithOperationAndWithoutPassword()
    {
        await using var host = await CoordinationTestHost.StartAsync(database);

        await RegisterAsync(host, "EMP010");

        Assert.Contains(host.Log.Entries, e => Equals(e.Properties.GetValueOrDefault("Operation"), "accounts.register"));
        Assert.DoesNotContain(host.Log.Entries, e => e.Everything.Contains(Password, StringComparison.Ordinal));
    }

    /// <summary>Проверяет, что сквозной traceId внешней области попадает в события сценария вместе с его операцией.</summary>
    [Fact]
    public async Task ScenarioEventsCarryTraceIdOfEnclosingScope()
    {
        await using var host = await CoordinationTestHost.StartAsync(database);
        var scopes = host.GetRequiredService<ILogContextScopeFactory>();

        using (scopes.Begin(operation: "POST /api/v1/auth/register", traceId: "trace-42"))
            await RegisterAsync(host, "EMP011");

        var finished = Assert.Single(host.Log.Entries, e => Equals(e.Properties.GetValueOrDefault("EventCode"), "scenario.finished"));
        Assert.Equal("trace-42", finished.Properties["TraceId"]);
        Assert.Equal("accounts.register", finished.Properties["Operation"]);
    }

    /// <summary>Проверяет, что сбой вывода журнала не меняет исход сценария.</summary>
    [Fact]
    public async Task FailingLogOutputDoesNotChangeScenarioOutcome()
    {
        await using var host = await CoordinationTestHost.StartAsync(
            database,
            services => services.AddSingleton<ILoggerProvider, ThrowingLoggerProvider>());

        var registered = await RegisterAsync(host, "EMP012");

        Assert.Equal(ScenarioOutcome.Succeeded, registered.Outcome);
        var profile = await host.CallAsync<IAccountCoordinator, ScenarioResult<ProfileView>>(
            accounts => accounts.GetProfileAsync(registered.Data!.Id, CancellationToken.None));
        Assert.Equal(ScenarioOutcome.Succeeded, profile.Outcome);
    }

    /// <summary>Проверяет, что сценарии сеанса, пароля и логина не пишут в журнал ни токенов, ни паролей.</summary>
    [Fact]
    public async Task SessionAndCredentialScenariosLogNeitherTokensNorPasswords()
    {
        const string newPassword = "Other#Secret8";
        string[] tokens = ["refresh-secret-1", "refresh-secret-2", "refresh-secret-3"];
        await using var host = await CoordinationTestHost.StartAsync(database);
        var user = (await RegisterAsync(host, "EMP013")).Data!;

        await host.CallAsync<ISessionCoordinator>(s => s.StoreRefreshTokenAsync(user.Id, tokens[0], CancellationToken.None));
        await host.CallAsync<ISessionCoordinator, ScenarioResult<SessionUserView>>(
            s => s.RotateRefreshTokenAsync(tokens[0], tokens[1], CancellationToken.None));
        await host.CallAsync<IAccountCoordinator, ScenarioResult<SessionUserView>>(
            a => a.ChangePasswordAsync(user.Id, Password, newPassword, tokens[1], CancellationToken.None));
        await host.CallAsync<IAccountCoordinator, ScenarioResult>(
            a => a.ChangeLoginAsync(user.Id, "lebedev7", newPassword, CancellationToken.None));
        await host.CallAsync<ISessionCoordinator, ScenarioResult<SessionUserView>>(
            s => s.RotateRefreshTokenAsync(tokens[0], tokens[2], CancellationToken.None));
        await host.CallAsync<ISessionCoordinator>(s => s.LogoutAsync(user.Id, tokens[1], pushEndpoint: null, CancellationToken.None));

        Assert.Contains(host.Log.Entries, e => Equals(e.Properties.GetValueOrDefault("EventCode"), "scenario.finished"));
        foreach (var secret in tokens.Append(Password).Append(newPassword))
            Assert.DoesNotContain(host.Log.Entries, e => e.Everything.Contains(secret, StringComparison.Ordinal));
    }

    /// <summary>
    /// Проверяет, что строка поиска сотрудников не попадает в журнал: запрос поиска журналируется, а его значение —
    /// нет.
    /// </summary>
    [Fact]
    public async Task EmployeeSearchStringIsNotLogged()
    {
        const string search = "Секретныйпоиск";
        await using var host = await CoordinationTestHost.StartAsync(database);
        var admin = (await RegisterAsync(host, "ADM001")).Data!;

        var result = await host.CallAsync<IAccountCoordinator, ScenarioResult<PageView<UserSummaryView>>>(
            a => a.SearchUsersAsync(admin.Id, search, null, null, CancellationToken.None));

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Contains(host.Log.Entries, e => e.Message.Contains("ILIKE", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(host.Log.Entries, e => e.Everything.Contains(search, StringComparison.OrdinalIgnoreCase));
    }

    private static Task<ScenarioResult<ProfileView>> RegisterAsync(CoordinationTestHost host, string employeeId) =>
        host.CallAsync<IAccountCoordinator, ScenarioResult<ProfileView>>(accounts => accounts.RegisterAsync(
            new RegisterCommand(employeeId, Password, "Сергей", "Лебедев", null), CancellationToken.None));

    private sealed class ThrowingLoggerProvider : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ThrowingLogger();

        public void Dispose()
        {
        }

        private sealed class ThrowingLogger : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                throw new IOException("Сборщик журнала недоступен.");
        }
    }
}
