using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.Input.Security;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Input.Tests.Http;

/// <summary>Поиск сотрудников для «Назначить место» и доступ к нему через HTTP на настоящей координации.</summary>
[Collection(PostgresCollection.Name)]
public sealed class AdminUsersTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string SearchPath = "/api/v1/admin/users/search";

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
    /// Администратор ищет по ФИО — <c>200</c>: страница сотрудников с ID, ID сотрудника, ФИО, ролью и метками строками,
    /// по алфавиту фамилий; курсор ведёт на следующую страницу.
    /// </summary>
    [Fact]
    public async Task AdministratorSearchesEmployeesPageByPage()
    {
        using var client = App.CreateClient();
        var adminToken = (await client.RegisterAsync("ADM001", "Админов", "Пётр")).AccessToken();
        var ivanov = await client.RegisterAsync("EMP011", "Иванов", "Иван", "Иванович");
        using (var tag = await client.SendWithTokenAsync(HttpMethod.Put, "/api/v1/me/tags/ElectricVehicle", ivanov.AccessToken()))
            Assert.Equal(HttpStatusCode.NoContent, tag.StatusCode);
        await client.RegisterAsync("EMP012", "Иванова", "Мария");
        await client.RegisterAsync("EMP013", "Петров", "Пётр");

        using var first = await client.SendWithTokenAsync(HttpMethod.Post, SearchPath, adminToken, new { search = "иванов", limit = 1 });
        var firstPage = await first.ReadJsonAsync(HttpStatusCode.OK);
        var cursor = firstPage["nextCursor"]!.GetValue<string>();
        using var second = await client.SendWithTokenAsync(HttpMethod.Post, SearchPath, adminToken, new { search = "иванов", cursor, limit = 1 });
        var secondPage = await second.ReadJsonAsync(HttpStatusCode.OK);

        var found = Assert.Single(firstPage["items"]!.AsArray())!;
        Assert.Equal(ivanov.UserId().ToString(), found["id"]!.GetValue<string>());
        Assert.Equal("EMP011", found["employeeId"]!.GetValue<string>());
        Assert.Equal("Иванов Иван Иванович", found["fullName"]!.GetValue<string>());
        Assert.Equal("Employee", found["role"]!.GetValue<string>());
        Assert.Equal(["ElectricVehicle"], found["tags"]!.AsArray().Select(value => value!.GetValue<string>()));
        Assert.Equal("Иванова Мария", Assert.Single(secondPage["items"]!.AsArray())!["fullName"]!.GetValue<string>());
        Assert.Null(secondPage["nextCursor"]);
    }

    /// <summary>Сотрудник на поиске — <c>403 forbidden</c> без данных о сотрудниках.</summary>
    [Fact]
    public async Task EmployeeGetsForbiddenWithoutData()
    {
        using var client = App.CreateClient();
        var employeeToken = (await client.RegisterAsync("EMP014", "Сидоров", "Олег")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, SearchPath, employeeToken, new { search = "Сидоров" });

        var text = await response.Content.ReadAsStringAsync();
        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Forbidden, "forbidden");
        Assert.DoesNotContain("Сидоров", text);
        Assert.DoesNotContain("items", text);
    }

    /// <summary>
    /// Разжалованный администратор: в живом access-токене роль Admin, а в БД — сотрудник. Политика пропускает
    /// запрос, координация отвечает <c>403 forbidden</c>, данных нет.
    /// </summary>
    [Fact]
    public async Task DemotedAdministratorWithLiveTokenGetsNoData()
    {
        using var client = App.CreateClient();
        var demoted = await client.RegisterAsync("EMP015", "Бывший", "Админ");
        var staleToken = App.Services.GetRequiredService<IAccessTokenIssuer>().Issue(demoted.UserId(), UserRole.Admin).Value;

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, SearchPath, staleToken, new { search = "Бывший" });

        var text = await response.Content.ReadAsStringAsync();
        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Forbidden, "forbidden");
        Assert.DoesNotContain("Бывший", text);
    }
}
