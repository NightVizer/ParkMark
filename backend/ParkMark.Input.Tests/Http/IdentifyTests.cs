using System.Net;
using System.Net.Http.Json;
using ParkMark.Coordination;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Http;

/// <summary>«Проверить ID» через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class IdentifyTests(PostgresDatabase database) : IAsyncLifetime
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

    /// <summary>ID есть в списке сотрудников и ещё не зарегистрирован — <c>204</c> без тела.</summary>
    [Fact]
    public async Task KnownUnregisteredEmployeeGetsNoContent()
    {
        using var client = App.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "EMP001" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }

    /// <summary>
    /// ID нет в списке сотрудников — ошибка ввода <c>400 employee_not_found</c> в формате ApiProblem: ID пришёл в
    /// теле, а не в пути.
    /// </summary>
    [Fact]
    public async Task UnknownEmployeeIsBadRequestProblem()
    {
        using var client = App.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "NOBODY" });

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "employee_not_found");
        Assert.Null(problem.Errors);
        Assert.Null(problem.AlternativeAddress);
    }

    /// <summary>Сотрудник уже зарегистрирован — <c>409 employee_already_registered</c>.</summary>
    [Fact]
    public async Task RegisteredEmployeeGetsConflictProblem()
    {
        var registered = await App.CallAsync<IAccountCoordinator, ScenarioResult<ProfileView>>(accounts =>
            accounts.RegisterAsync(
                new RegisterCommand("EMP002", "Secret#Pass1", "Тест", "Тестов", null), CancellationToken.None));
        Assert.Equal(ScenarioOutcome.Succeeded, registered.Outcome);
        using var client = App.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "EMP002" });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "employee_already_registered");
    }
}
