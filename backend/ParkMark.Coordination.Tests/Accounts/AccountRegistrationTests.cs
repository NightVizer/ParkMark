using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Accounts;

/// <summary>Проверяет проверку ID сотрудника, регистрацию, вход и профиль.</summary>
[Collection(PostgresCollection.Name)]
public sealed class AccountRegistrationTests(PostgresDatabase database) : IAsyncLifetime
{
    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>Проверяет, что ID, которого нет в списке сотрудников, не найден.</summary>
    [Fact]
    public async Task IdentifyingUnknownEmployeeIdIsRefusedAsNotFound()
    {
        var result = await _host.CallAsync<IAccountCoordinator, ScenarioResult>(
            accounts => accounts.IdentifyAsync("NO-SUCH-ID", CancellationToken.None));

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.EmployeeNotFound, result.Error?.Code);
    }

    /// <summary>Проверяет, что ID из списка сотрудников, ещё не зарегистрированный, проходит проверку.</summary>
    [Fact]
    public async Task IdentifyingListedUnregisteredEmployeeSucceeds()
    {
        var result = await _host.CallAsync<IAccountCoordinator, ScenarioResult>(
            accounts => accounts.IdentifyAsync("EMP001", CancellationToken.None));

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Error);
    }

    /// <summary>Проверяет, что регистрация создаёт профиль с логином, равным ID сотрудника, и ролью из списка.</summary>
    [Fact]
    public async Task RegisteringListedEmployeeCreatesProfileWithLoginEqualToEmployeeId()
    {
        var result = await RegisterAsync(new RegisterCommand("EMP002", "Secret#Pass1", "Иван", "Петров", "Сергеевич"));

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var profile = Assert.IsType<ProfileView>(result.Data);
        Assert.NotEqual(Guid.Empty, profile.Id);
        Assert.Equal("EMP002", profile.EmployeeId);
        Assert.Equal("EMP002", profile.Login);
        Assert.Equal("Иван", profile.FirstName);
        Assert.Equal("Петров", profile.LastName);
        Assert.Equal("Сергеевич", profile.MiddleName);
        Assert.Equal(UserRole.Employee, profile.Role);
        Assert.Empty(profile.Tags);
    }

    /// <summary>Проверяет, что после регистрации тот же ID отклоняется как уже зарегистрированный.</summary>
    [Fact]
    public async Task IdentifyingRegisteredEmployeeIsRefusedAsAlreadyRegistered()
    {
        await RegisterAsync(new RegisterCommand("EMP003", "Secret#Pass1", "Анна", "Смирнова", null));

        var result = await _host.CallAsync<IAccountCoordinator, ScenarioResult>(
            accounts => accounts.IdentifyAsync("EMP003", CancellationToken.None));

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.EmployeeAlreadyRegistered, result.Error?.Code);
    }

    /// <summary>Проверяет, что повторная регистрация того же ID отклоняется как уже зарегистрированная.</summary>
    [Fact]
    public async Task RegisteringSameEmployeeTwiceIsRefusedAsAlreadyRegistered()
    {
        await RegisterAsync(new RegisterCommand("EMP004", "Secret#Pass1", "Олег", "Иванов", null));

        var result = await RegisterAsync(new RegisterCommand("EMP004", "Other#Pass2", "Олег", "Иванов", null));

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.EmployeeAlreadyRegistered, result.Error?.Code);
    }

    /// <summary>Проверяет, что регистрация ID, которого нет в списке сотрудников, отклоняется как ненайденная.</summary>
    [Fact]
    public async Task RegisteringUnknownEmployeeIdIsRefusedAsNotFound()
    {
        var result = await RegisterAsync(new RegisterCommand("NO-SUCH-ID", "Secret#Pass1", "Пётр", "Козлов", null));

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.EmployeeNotFound, result.Error?.Code);
    }

    /// <summary>Проверяет, что регистрация отклоняется, если логин, равный ID, уже взял другой пользователь.</summary>
    [Fact]
    public async Task RegisteringEmployeeWhoseIdIsTakenAsLoginIsRefusedAsLoginTaken()
    {
        await _host.SeedAsync(async services =>
        {
            var other = new User("OLD-7", "Secret#Pass1", "Мария", "Орлова", UserRole.Employee);
            other.ChangeLogin("EMP005");
            await services.GetRequiredService<IUserRepository>().AddAsync(other);
        });

        var result = await RegisterAsync(new RegisterCommand("EMP005", "Secret#Pass1", "Пётр", "Козлов", null));

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.LoginTaken, result.Error?.Code);
    }

    /// <summary>Проверяет, что администратор из списка сотрудников регистрируется с ролью администратора.</summary>
    [Fact]
    public async Task RegisteringListedAdministratorGivesAdminRole()
    {
        var result = await RegisterAsync(new RegisterCommand("ADM001", "Secret#Pass1", "Елена", "Соколова", null));

        Assert.Equal(UserRole.Admin, result.Data?.Role);
    }

    /// <summary>Проверяет, что из двух одновременных регистраций одного ID создаётся одна учётная запись.</summary>
    [Fact]
    public async Task ConcurrentRegistrationsOfSameEmployeeCreateOneAccount()
    {
        var command = new RegisterCommand("EMP006", "Secret#Pass1", "Илья", "Морозов", null);

        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => RegisterAsync(command))));

        Assert.Single(results, r => r.Outcome == ScenarioOutcome.Succeeded);
        var refused = Assert.Single(results, r => r.Outcome == ScenarioOutcome.Denied);
        Assert.Equal(CoordinationErrorCodes.EmployeeAlreadyRegistered, refused.Error?.Code);
    }

    /// <summary>Проверяет, что вход с верными логином и паролем возвращает профиль зарегистрированного пользователя.</summary>
    [Fact]
    public async Task LoggingInWithCorrectPasswordReturnsProfile()
    {
        var registered = await RegisterAsync(new RegisterCommand("EMP007", "Secret#Pass1", "Нина", "Белова", null));

        var result = await LoginAsync("EMP007", "Secret#Pass1");

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(registered.Data?.Id, result.Data?.Id);
        Assert.Equal("EMP007", result.Data?.Login);
    }

    /// <summary>Проверяет, что неверный пароль отклоняется общим кодом неверных учётных данных.</summary>
    [Fact]
    public async Task LoggingInWithWrongPasswordIsRefusedAsInvalidCredentials()
    {
        await RegisterAsync(new RegisterCommand("EMP008", "Secret#Pass1", "Дмитрий", "Волков", null));

        var result = await LoginAsync("EMP008", "Wrong#Pass9");

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.InvalidCredentials, result.Error?.Code);
    }

    /// <summary>Проверяет, что неизвестный логин отклоняется тем же кодом, что и неверный пароль.</summary>
    [Fact]
    public async Task LoggingInWithUnknownLoginIsRefusedAsInvalidCredentials()
    {
        var result = await LoginAsync("nobody1", "Secret#Pass1");

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.InvalidCredentials, result.Error?.Code);
    }

    /// <summary>Проверяет, что профиль зарегистрированного пользователя возвращается по его идентификатору.</summary>
    [Fact]
    public async Task GettingProfileOfRegisteredUserReturnsIt()
    {
        var registered = await RegisterAsync(new RegisterCommand("EMP009", "Secret#Pass1", "Ольга", "Новикова", null));

        var result = await GetProfileAsync(registered.Data!.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var profile = Assert.IsType<ProfileView>(result.Data);
        Assert.Equal(registered.Data.Id, profile.Id);
        Assert.Equal("EMP009", profile.EmployeeId);
        Assert.Equal("EMP009", profile.Login);
        Assert.Equal("Ольга", profile.FirstName);
        Assert.Equal("Новикова", profile.LastName);
        Assert.Null(profile.MiddleName);
        Assert.Equal(UserRole.Employee, profile.Role);
        Assert.Empty(profile.Tags);
    }

    /// <summary>Проверяет, что профиль несуществующего пользователя отклоняется как неаутентифицированный.</summary>
    [Fact]
    public async Task GettingProfileOfMissingUserIsRefusedAsUnauthenticated()
    {
        var result = await GetProfileAsync(Guid.NewGuid());

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.Unauthenticated, result.Error?.Code);
    }

    private Task<ScenarioResult<ProfileView>> RegisterAsync(RegisterCommand command) =>
        _host.CallAsync<IAccountCoordinator, ScenarioResult<ProfileView>>(
            accounts => accounts.RegisterAsync(command, CancellationToken.None));

    private Task<ScenarioResult<ProfileView>> LoginAsync(string login, string password) =>
        _host.CallAsync<IAccountCoordinator, ScenarioResult<ProfileView>>(
            accounts => accounts.LoginAsync(login, password, CancellationToken.None));

    private Task<ScenarioResult<ProfileView>> GetProfileAsync(Guid userId) =>
        _host.CallAsync<IAccountCoordinator, ScenarioResult<ProfileView>>(
            accounts => accounts.GetProfileAsync(userId, CancellationToken.None));
}
