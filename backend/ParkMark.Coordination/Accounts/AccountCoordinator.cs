using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Accounts;

/// <summary>Сценарии учётной записи сотрудника.</summary>
internal sealed class AccountCoordinator(
    ScenarioRunner runner,
    IUserRepository users,
    IEmployeeDirectory employees) : IAccountCoordinator
{
    private static readonly Lazy<User> TimingDummy = new(() =>
        new User("timing-dummy", Guid.NewGuid().ToString("N"), "-", "-", UserRole.Employee));

    /// <inheritdoc />
    public async Task<ScenarioResult> IdentifyAsync(string employeeId, CancellationToken ct)
    {
        if (employees.Find(employeeId) is null)
            return ScenarioResult.Fail(CoordinationErrorCodes.EmployeeNotFound);

        if (await users.GetByEmployeeIdAsync(employeeId, ct) is not null)
            return ScenarioResult.Fail(CoordinationErrorCodes.EmployeeAlreadyRegistered);

        return ScenarioResult.Ok();
    }

    /// <inheritdoc />
    public Task<ScenarioResult<ProfileView>> RegisterAsync(RegisterCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        return runner.RunAsync<ProfileView>("accounts.register", async (_, token) =>
        {
            var employee = employees.Find(command.EmployeeId);
            if (employee is null)
                return ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.EmployeeNotFound);

            if (await users.GetByEmployeeIdAsync(employee.EmployeeId, token) is not null)
                return ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.EmployeeAlreadyRegistered);

            if (await users.ExistsByLoginAsync(employee.EmployeeId, token))
                return ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.LoginTaken);

            var user = new User(
                employee.EmployeeId,
                command.Password,
                command.FirstName,
                command.LastName,
                employee.Role,
                middleName: command.MiddleName);
            await users.AddAsync(user, token);
            return ScenarioResult<ProfileView>.Ok(ToProfile(user));
        }, ct);
    }

    /// <inheritdoc />
    public async Task<ScenarioResult<ProfileView>> LoginAsync(string login, string password, CancellationToken ct)
    {
        var user = await users.GetByLoginAsync(login, ct);
        if (user is null)
        {
            // Сверка с фиктивным пользователем уравнивает время ответа: по нему не узнать, есть ли такой логин.
            TimingDummy.Value.VerifyPassword(password);
            return ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.InvalidCredentials);
        }

        if (!user.VerifyPassword(password))
            return ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.InvalidCredentials);

        return ScenarioResult<ProfileView>.Ok(ToProfile(user));
    }

    /// <inheritdoc />
    public async Task<ScenarioResult<ProfileView>> GetProfileAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct);
        return user is null
            ? ScenarioResult<ProfileView>.Fail(CoordinationErrorCodes.Unauthenticated)
            : ScenarioResult<ProfileView>.Ok(ToProfile(user));
    }

    private static ProfileView ToProfile(User user) => new(
        user.Id,
        user.EmployeeId,
        user.Login,
        user.FirstName,
        user.LastName,
        user.MiddleName,
        user.Role,
        user.Tags.Order().ToArray());
}
