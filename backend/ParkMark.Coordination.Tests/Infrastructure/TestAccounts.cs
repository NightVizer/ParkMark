using ParkMark.Coordination.Accounts;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Регистрация пользователей теста через настоящий сценарий регистрации.</summary>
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
}
