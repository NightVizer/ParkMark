using Microsoft.Extensions.Options;
using ParkMark.BusinessLogic.Access;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Accounts;

/// <summary>Сценарии учётной записи сотрудника. Пароли, токены и строка поиска в журнал не пишутся.</summary>
internal sealed class AccountCoordinator(
    ScenarioRunner runner,
    IUserRepository users,
    IEmployeeDirectory employees,
    RefreshTokenStore refreshTokens,
    ParkingSnapshotReader snapshots,
    AccessGuard guard,
    IUserTagRules tagRules,
    IOptions<CoordinationOptions> options) : IAccountCoordinator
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

    /// <inheritdoc />
    public Task<ScenarioResult> ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        string keepRefreshToken,
        CancellationToken ct) =>
        runner.RunAsync("accounts.change-password", async (scope, token) =>
        {
            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return ScenarioResult.Fail(CoordinationErrorCodes.Unauthenticated);

            if (!user.VerifyPassword(currentPassword))
                return ScenarioResult.Fail(CoordinationErrorCodes.WrongCurrentPassword);

            try
            {
                user.ChangePassword(newPassword);
            }
            catch (ArgumentException)
            {
                return ScenarioResult.Fail(CoordinationErrorCodes.ValidationFailed);
            }

            // Остаётся только токен текущего сеанса. Неизвестный или чужой токен не совпадёт ни с одним токеном
            // пользователя, и тогда отзываются все.
            var kept = await refreshTokens.FindAsync(keepRefreshToken, token);
            await refreshTokens.RevokeActiveAsync(user.Id, kept?.Id, scope.Now, token);
            return ScenarioResult.Ok();
        }, ct);

    /// <inheritdoc />
    public Task<ScenarioResult> ChangeLoginAsync(
        Guid userId,
        string newLogin,
        string currentPassword,
        CancellationToken ct) =>
        runner.RunAsync("accounts.change-login", async (_, token) =>
        {
            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return ScenarioResult.Fail(CoordinationErrorCodes.Unauthenticated);

            if (!user.VerifyPassword(currentPassword))
                return ScenarioResult.Fail(CoordinationErrorCodes.WrongCurrentPassword);

            // Свой текущий логин — менять нечего (решение 14.12.2026).
            if (string.Equals(newLogin, user.Login, StringComparison.Ordinal))
                return ScenarioResult.Ok();

            // Одновременную смену на тот же логин отсекает UNIQUE: повтор сценария увидит логин занятым.
            if (await users.ExistsByLoginAsync(newLogin, token))
                return ScenarioResult.Fail(CoordinationErrorCodes.LoginTaken);

            try
            {
                user.ChangeLogin(newLogin);
            }
            catch (ArgumentException)
            {
                return ScenarioResult.Fail(CoordinationErrorCodes.ValidationFailed);
            }

            return ScenarioResult.Ok();
        }, ct);

    /// <inheritdoc />
    public Task<ScenarioResult> ChangeOwnTagAsync(Guid userId, UserTag tag, bool enable, CancellationToken ct) =>
        runner.RunAsync("accounts.change-own-tag", async (_, token) =>
        {
            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return ScenarioResult.Fail(CoordinationErrorCodes.Unauthenticated);

            var snapshot = await snapshots.ReadForChangeAsync(token);
            var decision = tagRules.ChangeOwnTag(snapshot.Actor(user), tag, enable);
            switch (decision.Outcome)
            {
                case TagChangeOutcome.Denied:
                    return ScenarioResult.Fail(decision.Denial switch
                    {
                        TagChangeDenial.ActiveState => CoordinationErrorCodes.ActiveState,
                        var denial => throw new InvalidOperationException($"Неизвестный отказ смены метки: {denial}.")
                    });
                case TagChangeOutcome.NoChange:
                    return ScenarioResult.Ok();
            }

            if (decision.Enabled)
            {
                user.GrantTag(tag);
                await users.GrantTagAsync(user.Id, tag, token);
            }
            else
            {
                user.RevokeTag(tag);
                await users.RevokeTagAsync(user.Id, tag, token);
            }

            return ScenarioResult.Ok();
        }, ct);

    /// <inheritdoc />
    public async Task<ScenarioResult<PageView<UserSummaryView>>> SearchUsersAsync(
        Guid adminId,
        string search,
        string? cursor,
        int? limit,
        CancellationToken ct)
    {
        if (await guard.FindAdminAsync(adminId, ct) is null)
            return ScenarioResult<PageView<UserSummaryView>>.Fail(CoordinationErrorCodes.Forbidden);

        var pageLimit = limit ?? options.Value.DefaultPageLimit;
        if (pageLimit < 1)
            return ScenarioResult<PageView<UserSummaryView>>.Fail(CoordinationErrorCodes.ValidationFailed);

        RepositoryPage<User> page;
        try
        {
            page = await users.SearchAsync(search, cursor, Math.Min(pageLimit, options.Value.MaxPageLimit), ct);
        }
        catch (ArgumentException e) when (e.ParamName == "cursor")
        {
            // По контракту IUserRepository.SearchAsync испорченный курсор — ArgumentException с параметром «cursor».
            return ScenarioResult<PageView<UserSummaryView>>.Fail(CoordinationErrorCodes.ValidationFailed);
        }

        return ScenarioResult<PageView<UserSummaryView>>.Ok(
            new PageView<UserSummaryView>(page.Items.Select(ToSummary).ToArray(), page.NextCursor));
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

    private static UserSummaryView ToSummary(User user) => new(
        user.Id,
        user.EmployeeId,
        FullName(user),
        user.Role,
        user.Tags.Order().ToArray());

    /// <summary>«Фамилия Имя Отчество»; без отчества — «Фамилия Имя».</summary>
    private static string FullName(User user) =>
        string.Join(' ', new[] { user.LastName, user.FirstName, user.MiddleName }.Where(p => !string.IsNullOrWhiteSpace(p)));
}
