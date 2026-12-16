using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Tests.Infrastructure;

namespace ParkMark.Coordination.Tests.Accounts;

/// <summary>
/// Проверяет сценарии учётной записи <see cref="IAccountCoordinator"/>. Класс разбит по файлам на группы сценариев:
/// регистрация и вход, пароль и логин, свои метки, поиск сотрудников.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed partial class AccountCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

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
