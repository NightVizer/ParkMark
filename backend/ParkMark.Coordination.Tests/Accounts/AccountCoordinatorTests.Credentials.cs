using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Accounts;

/// <summary>Смена пароля и логина.</summary>
public sealed partial class AccountCoordinatorTests
{
    private const string NewPassword = "Fresh#Pass2";

    /// <summary>Проверяет, что после смены пароля вход идёт по новому паролю, а старый не подходит.</summary>
    [Fact]
    public async Task ChangingPasswordReplacesIt()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "current-token");

        var result = await ChangePasswordAsync(user.Id, TestAccounts.Password, NewPassword, "current-token");

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(ScenarioOutcome.Succeeded, (await LoginAsync("EMP001", NewPassword)).Outcome);
        Assert.Equal(CoordinationErrorCodes.InvalidCredentials, (await LoginAsync("EMP001", TestAccounts.Password)).Error?.Code);
    }

    /// <summary>
    /// Проверяет, что смена пароля возвращает сотрудника с ролью из БД: по ней входной слой выпускает новый
    /// access-токен, а роль из токена запроса не продлевается.
    /// </summary>
    [Theory]
    [InlineData("EMP001", UserRole.Employee)]
    [InlineData("ADM001", UserRole.Admin)]
    public async Task ChangingPasswordReturnsUserWithRoleFromDatabase(string employeeId, UserRole role)
    {
        var user = await _host.RegisterAsync(employeeId);
        await _host.StoreRefreshTokenAsync(user.Id, "current-token");

        var result = await ChangePasswordAsync(user.Id, TestAccounts.Password, NewPassword, "current-token");

        Assert.Equal(new SessionUserView(user.Id, role), result.Data);
    }

    /// <summary>
    /// Проверяет, что неверный текущий пароль отклоняется, а пароль и токены остаются прежними: транзакция откатана.
    /// </summary>
    [Fact]
    public async Task ChangingPasswordWithWrongCurrentPasswordIsRefusedAndChangesNothing()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "current-token");
        await _host.StoreRefreshTokenAsync(user.Id, "other-token");

        var result = await ChangePasswordAsync(user.Id, "Wrong#Pass9", NewPassword, "current-token");

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.WrongCurrentPassword, result.Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, (await LoginAsync("EMP001", TestAccounts.Password)).Outcome);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("other-token", "other-token-2")).Outcome);
    }

    /// <summary>Проверяет, что смена пароля отзывает все прочие токены пользователя, а сохраняемый остаётся.</summary>
    [Fact]
    public async Task ChangingPasswordRevokesOtherTokensAndKeepsCurrentOne()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "current-token");
        await _host.StoreRefreshTokenAsync(user.Id, "laptop-token");
        await _host.StoreRefreshTokenAsync(user.Id, "phone-token");

        await ChangePasswordAsync(user.Id, TestAccounts.Password, NewPassword, "current-token");

        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("laptop-token", "x-1")).Error?.Code);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("phone-token", "x-2")).Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("current-token", "current-token-2")).Outcome);
    }

    /// <summary>Проверяет, что неизвестный refresh-токен отклоняется без отзыва действующих сеансов.</summary>
    [Fact]
    public async Task ChangingPasswordWithUnknownKeptTokenKeepsSessions()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "laptop-token");
        await _host.StoreRefreshTokenAsync(user.Id, "phone-token");

        var result = await ChangePasswordAsync(user.Id, TestAccounts.Password, NewPassword, "no-such-token");

        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, result.Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("laptop-token", "x-1")).Outcome);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("phone-token", "x-2")).Outcome);
    }

    /// <summary>Проверяет, что чужой refresh-токен отклоняется, а оба сеанса остаются действующими.</summary>
    [Fact]
    public async Task ChangingPasswordWithForeignKeptTokenKeepsBothSessions()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await _host.StoreRefreshTokenAsync(user.Id, "own-token");
        await _host.StoreRefreshTokenAsync(other.Id, "other-token");

        var result = await ChangePasswordAsync(user.Id, TestAccounts.Password, NewPassword, "other-token");

        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, result.Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("own-token", "x-1")).Outcome);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("other-token", "other-token-2")).Outcome);
    }

    /// <summary>Проверяет, что пустой новый пароль отклоняется как неверные данные.</summary>
    [Fact]
    public async Task ChangingPasswordToBlankIsRefusedAsValidationFailed()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "current-token");

        var result = await ChangePasswordAsync(user.Id, TestAccounts.Password, "   ", "current-token");

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, result.Error?.Code);
    }

    /// <summary>Проверяет, что смена пароля несуществующего пользователя отклоняется как неаутентифицированная.</summary>
    [Fact]
    public async Task ChangingPasswordOfMissingUserIsRefusedAsUnauthenticated()
    {
        var result = await ChangePasswordAsync(Guid.NewGuid(), TestAccounts.Password, NewPassword, "no-such-token");

        Assert.Equal(CoordinationErrorCodes.Unauthenticated, result.Error?.Code);
    }

    /// <summary>Проверяет, что после смены логина вход и профиль идут под новым логином, а старый не подходит.</summary>
    [Fact]
    public async Task ChangingLoginLetsUserLogInWithNewLogin()
    {
        var user = await _host.RegisterAsync("EMP001");

        var result = await ChangeLoginAsync(user.Id, "ivanov7", TestAccounts.Password);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(user.Id, (await LoginAsync("ivanov7", TestAccounts.Password)).Data?.Id);
        Assert.Equal(CoordinationErrorCodes.InvalidCredentials, (await LoginAsync("EMP001", TestAccounts.Password)).Error?.Code);
        Assert.Equal("ivanov7", (await GetProfileAsync(user.Id)).Data?.Login);
    }

    /// <summary>Проверяет, что смена логина на свой же текущий — успех без изменений.</summary>
    [Fact]
    public async Task ChangingLoginToOwnCurrentLoginSucceedsWithoutChange()
    {
        var user = await _host.RegisterAsync("EMP001");

        var result = await ChangeLoginAsync(user.Id, "EMP001", TestAccounts.Password);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(user.Id, (await LoginAsync("EMP001", TestAccounts.Password)).Data?.Id);
    }

    /// <summary>Проверяет, что смена логина с неверным паролем отклоняется, а логин остаётся прежним.</summary>
    [Fact]
    public async Task ChangingLoginWithWrongPasswordIsRefused()
    {
        var user = await _host.RegisterAsync("EMP001");

        var result = await ChangeLoginAsync(user.Id, "ivanov7", "Wrong#Pass9");

        Assert.Equal(CoordinationErrorCodes.WrongCurrentPassword, result.Error?.Code);
        Assert.Equal("EMP001", (await GetProfileAsync(user.Id)).Data?.Login);
    }

    /// <summary>Проверяет, что логин, который уже занят другим пользователем, отклоняется.</summary>
    [Fact]
    public async Task ChangingLoginToTakenOneIsRefusedAsLoginTaken()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.RegisterAsync("EMP002");

        var result = await ChangeLoginAsync(user.Id, "EMP002", TestAccounts.Password);

        Assert.Equal(CoordinationErrorCodes.LoginTaken, result.Error?.Code);
    }

    /// <summary>Проверяет, что логин без шести символов, буквы или цифры отклоняется как неверные данные.</summary>
    [Theory]
    [InlineData("iva07")]
    [InlineData("ivanovv")]
    [InlineData("1234567")]
    public async Task ChangingLoginToMalformedOneIsRefusedAsValidationFailed(string newLogin)
    {
        var user = await _host.RegisterAsync("EMP001");

        var result = await ChangeLoginAsync(user.Id, newLogin, TestAccounts.Password);

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, result.Error?.Code);
        Assert.Equal("EMP001", (await GetProfileAsync(user.Id)).Data?.Login);
    }

    /// <summary>Проверяет, что из двух одновременных смен на один логин вторая получает «логин занят».</summary>
    [Fact]
    public async Task ConcurrentChangesToSameLoginGiveItToOneUser()
    {
        var first = await _host.RegisterAsync("EMP001");
        var second = await _host.RegisterAsync("EMP002");

        var results = await Task.WhenAll(
            Task.Run(() => ChangeLoginAsync(first.Id, "shared7", TestAccounts.Password)),
            Task.Run(() => ChangeLoginAsync(second.Id, "shared7", TestAccounts.Password)));

        Assert.Single(results, r => r.Outcome == ScenarioOutcome.Succeeded);
        var refused = Assert.Single(results, r => r.Outcome == ScenarioOutcome.Denied);
        Assert.Equal(CoordinationErrorCodes.LoginTaken, refused.Error?.Code);
    }

    private Task<ScenarioResult<SessionUserView>> ChangePasswordAsync(
        Guid userId, string currentPassword, string newPassword, string keepRefreshToken) =>
        _host.CallAsync<IAccountCoordinator, ScenarioResult<SessionUserView>>(accounts => accounts.ChangePasswordAsync(
            userId, currentPassword, newPassword, keepRefreshToken, CancellationToken.None));

    private Task<ScenarioResult> ChangeLoginAsync(Guid userId, string newLogin, string currentPassword) =>
        _host.CallAsync<IAccountCoordinator, ScenarioResult>(
            accounts => accounts.ChangeLoginAsync(userId, newLogin, currentPassword, CancellationToken.None));
}
