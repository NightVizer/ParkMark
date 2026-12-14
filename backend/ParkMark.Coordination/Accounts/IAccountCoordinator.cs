namespace ParkMark.Coordination.Accounts;

/// <summary>Сценарии учётной записи сотрудника: регистрация, вход и профиль.</summary>
public interface IAccountCoordinator
{
    /// <summary>Проверяет, что ID есть в списке сотрудников и ещё не зарегистрирован.</summary>
    Task<ScenarioResult> IdentifyAsync(string employeeId, CancellationToken ct);

    /// <summary>Регистрирует сотрудника; логин равен ID сотрудника.</summary>
    Task<ScenarioResult<ProfileView>> RegisterAsync(RegisterCommand command, CancellationToken ct);

    /// <summary>Проверяет логин и пароль.</summary>
    Task<ScenarioResult<ProfileView>> LoginAsync(string login, string password, CancellationToken ct);

    /// <summary>Возвращает профиль пользователя.</summary>
    Task<ScenarioResult<ProfileView>> GetProfileAsync(Guid userId, CancellationToken ct);
}
