using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Accounts;

/// <summary>Поиск сотрудников администратором для «Назначить место».</summary>
public sealed partial class AccountCoordinatorTests
{
    /// <summary>Проверяет, что сотрудник без роли администратора искать не может.</summary>
    [Fact]
    public async Task SearchingAsEmployeeIsRefusedAsForbidden()
    {
        var employee = await _host.RegisterAsync("EMP001");

        var result = await SearchAsync(employee.Id, "Тестов");

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.Forbidden, result.Error?.Code);
    }

    /// <summary>Проверяет, что несуществующий пользователь искать не может.</summary>
    [Fact]
    public async Task SearchingAsMissingUserIsRefusedAsForbidden()
    {
        var result = await SearchAsync(Guid.NewGuid(), "Тестов");

        Assert.Equal(CoordinationErrorCodes.Forbidden, result.Error?.Code);
    }

    /// <summary>Проверяет, что поиск находит сотрудников по части фамилии без учёта регистра.</summary>
    [Fact]
    public async Task SearchFindsEmployeesByPartOfLastNameIgnoringCase()
    {
        var admin = await RegisterAdminAsync();
        await SeedUsersAsync(
            Employee("T-1", "Петров", "Иван"),
            Employee("T-2", "Петрова", "Анна"),
            Employee("T-3", "Сидоров", "Пётр"));

        var result = await SearchAsync(admin.Id, "петров");

        Assert.Equal(new[] { "T-1", "T-2" }, result.Data!.Items.Select(u => u.EmployeeId).Order());
    }

    /// <summary>Проверяет, что поиск находит сотрудника по ID сотрудника.</summary>
    [Fact]
    public async Task SearchFindsEmployeeByEmployeeId()
    {
        var admin = await RegisterAdminAsync();
        await SeedUsersAsync(
            Employee("T-207", "Петров", "Иван"),
            Employee("T-301", "Сидоров", "Пётр"));

        var result = await SearchAsync(admin.Id, "t-207");

        Assert.Equal("T-207", Assert.Single(result.Data!.Items).EmployeeId);
    }

    /// <summary>Проверяет, что каждое слово строки поиска должно найтись в ФИО или ID, в любом порядке.</summary>
    [Fact]
    public async Task SearchMatchesEveryWordInAnyOrder()
    {
        var admin = await RegisterAdminAsync();
        await SeedUsersAsync(
            Employee("T-1", "Петров", "Иван"),
            Employee("T-2", "Петрова", "Анна"),
            Employee("T-3", "Иванов", "Пётр"));

        var result = await SearchAsync(admin.Id, "Иван Петров");

        Assert.Equal("T-1", Assert.Single(result.Data!.Items).EmployeeId);
    }

    /// <summary>Проверяет, что символы шаблона в строке поиска ищутся как обычные символы.</summary>
    [Fact]
    public async Task SearchTreatsPatternCharactersLiterally()
    {
        var admin = await RegisterAdminAsync();
        await SeedUsersAsync(Employee("T-1", "Петров", "Иван"));

        var result = await SearchAsync(admin.Id, "%");

        Assert.Empty(result.Data!.Items);
    }

    /// <summary>Проверяет, что в найденном сотруднике есть полное ФИО «Фамилия Имя Отчество», роль и метки.</summary>
    [Fact]
    public async Task FoundEmployeeCarriesFullNameRoleAndTags()
    {
        var admin = await RegisterAdminAsync();
        var seeded = Employee("T-1", "Петров", "Иван", "Сергеевич", [UserTag.ElectricVehicle, UserTag.Disability]);
        await SeedUsersAsync(seeded, Employee("T-2", "Петрова", "Анна"));

        var result = await SearchAsync(admin.Id, "петров");

        var items = result.Data!.Items.OrderBy(u => u.EmployeeId).ToArray();
        Assert.Equal(seeded.Id, items[0].Id);
        Assert.Equal("T-1", items[0].EmployeeId);
        Assert.Equal("Петров Иван Сергеевич", items[0].FullName);
        Assert.Equal(UserRole.Employee, items[0].Role);
        Assert.Equal(new[] { UserTag.Disability, UserTag.ElectricVehicle }, items[0].Tags);
        Assert.Equal("Петрова Анна", items[1].FullName);
    }

    /// <summary>Проверяет, что по умолчанию на странице 20 сотрудников, а следующая страница даёт остальных.</summary>
    [Fact]
    public async Task SearchReturnsTwentyEmployeesPerPageByDefault()
    {
        var admin = await RegisterAdminAsync();
        await SeedUsersAsync(ManyEmployees(25));

        var first = await SearchAsync(admin.Id, "Многоэтажный");
        var second = await SearchAsync(admin.Id, "Многоэтажный", first.Data!.NextCursor);

        Assert.Equal(20, first.Data.Items.Count);
        Assert.NotNull(first.Data.NextCursor);
        Assert.Equal(5, second.Data!.Items.Count);
        Assert.Null(second.Data.NextCursor);
        Assert.Equal(25, first.Data.Items.Concat(second.Data.Items).Select(u => u.Id).Distinct().Count());
    }

    /// <summary>Проверяет, что на странице не больше 100 сотрудников, сколько бы ни запросили.</summary>
    [Fact]
    public async Task SearchReturnsAtMostHundredEmployeesPerPage()
    {
        var admin = await RegisterAdminAsync();
        await SeedUsersAsync(ManyEmployees(101));

        var result = await SearchAsync(admin.Id, "Многоэтажный", limit: 500);

        Assert.Equal(100, result.Data!.Items.Count);
        Assert.NotNull(result.Data.NextCursor);
    }

    /// <summary>Проверяет, что размер страницы меньше единицы отклоняется как неверные данные.</summary>
    [Fact]
    public async Task SearchWithNonPositiveLimitIsRefusedAsValidationFailed()
    {
        var admin = await RegisterAdminAsync();

        var result = await SearchAsync(admin.Id, "Тестов", limit: 0);

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, result.Error?.Code);
    }

    /// <summary>Проверяет, что испорченный курсор отклоняется как неверные данные.</summary>
    [Fact]
    public async Task SearchWithMalformedCursorIsRefusedAsValidationFailed()
    {
        var admin = await RegisterAdminAsync();

        var result = await SearchAsync(admin.Id, "Тестов", cursor: "not-a-cursor");

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, result.Error?.Code);
    }

    private Task<ProfileView> RegisterAdminAsync() =>
        _host.RegisterAsync("ADM001", firstName: "Елена", lastName: "Соколова");

    private Task<ScenarioResult<PageView<UserSummaryView>>> SearchAsync(
        Guid adminId, string search, string? cursor = null, int? limit = null) =>
        _host.CallAsync<IAccountCoordinator, ScenarioResult<PageView<UserSummaryView>>>(
            accounts => accounts.SearchUsersAsync(adminId, search, cursor, limit, CancellationToken.None));

    private Task SeedUsersAsync(params User[] users) =>
        _host.SeedAsync(async services =>
        {
            var repository = services.GetRequiredService<IUserRepository>();
            foreach (var user in users)
                await repository.AddAsync(user);
        });

    private static User Employee(
        string employeeId,
        string lastName,
        string firstName,
        string? middleName = null,
        IEnumerable<UserTag>? tags = null) =>
        new(employeeId, TestAccounts.Password, firstName, lastName, UserRole.Employee, tags, middleName);

    // Хеширование пароля медленное, поэтому много пользователей создаётся параллельно.
    private static User[] ManyEmployees(int count) =>
        Enumerable.Range(1, count)
            .AsParallel()
            .Select(n => Employee($"T-{n:000}", "Многоэтажный", $"Сотрудник{n:000}"))
            .ToArray();
}
