using ParkMark.Coordination.Accounts;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Пользователи и refresh-токены теста через настоящие сценарии регистрации и сеанса.</summary>
public static class TestAccounts
{
    /// <summary>Пароль, с которым регистрируются пользователи теста.</summary>
    public const string Password = "Secret#Pass1";

    /// <summary>Регистрирует сотрудника из списка допустимых ID и возвращает его профиль.</summary>
    public static async Task<ProfileView> RegisterAsync(
        this CoordinationTestHost host,
        string employeeId,
        string password = Password,
        string firstName = "Тест",
        string lastName = "Тестов")
    {
        var result = await host.CallAsync<IAccountCoordinator, ScenarioResult<ProfileView>>(accounts =>
            accounts.RegisterAsync(
                new RegisterCommand(employeeId, password, firstName, lastName, null),
                CancellationToken.None));

        return result.Data
            ?? throw new InvalidOperationException($"Регистрация {employeeId} в тесте отклонена: {result.Error?.Code}.");
    }

    /// <summary>Сохраняет выданный пользователю refresh-токен.</summary>
    public static Task StoreRefreshTokenAsync(this CoordinationTestHost host, Guid userId, string refreshToken) =>
        host.CallAsync<ISessionCoordinator>(
            sessions => sessions.StoreRefreshTokenAsync(userId, refreshToken, CancellationToken.None));

    /// <summary>Обменивает refresh-токен на новый.</summary>
    public static Task<ScenarioResult<SessionUserView>> RotateRefreshTokenAsync(
        this CoordinationTestHost host,
        string refreshToken,
        string newRefreshToken) =>
        host.CallAsync<ISessionCoordinator, ScenarioResult<SessionUserView>>(
            sessions => sessions.RotateRefreshTokenAsync(refreshToken, newRefreshToken, CancellationToken.None));
}
