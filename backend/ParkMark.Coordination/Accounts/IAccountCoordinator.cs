using ParkMark.Models;

namespace ParkMark.Coordination.Accounts;

/// <summary>
/// Сценарии учётной записи сотрудника: регистрация, вход, профиль, смена пароля, логина и своей метки, поиск
/// сотрудников администратором.
/// </summary>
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

    /// <summary>
    /// Меняет пароль, подтверждённый текущим, и в той же транзакции отзывает все прочие refresh-токены пользователя.
    /// <paramref name="keepRefreshToken"/> — токен текущего сеанса; если он не найден или чужой, отзываются все.
    /// Возвращает сотрудника с текущей ролью из БД: по ней выпускается новый access-токен, а не по роли из токена
    /// запроса.
    /// </summary>
    Task<ScenarioResult<SessionUserView>> ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        string keepRefreshToken,
        CancellationToken ct);

    /// <summary>Меняет логин, подтверждённый текущим паролем.</summary>
    Task<ScenarioResult> ChangeLoginAsync(Guid userId, string newLogin, string currentPassword, CancellationToken ct);

    /// <summary>Ставит или снимает свою метку, пока у пользователя нет действующей брони или занятого места.</summary>
    Task<ScenarioResult> ChangeOwnTagAsync(Guid userId, UserTag tag, bool enable, CancellationToken ct);

    /// <summary>
    /// Ищет сотрудников по ФИО и ID сотрудника постранично; доступно только администратору. Без
    /// <paramref name="limit"/> на странице 20 сотрудников, больше 100 не бывает.
    /// </summary>
    Task<ScenarioResult<PageView<UserSummaryView>>> SearchUsersAsync(
        Guid adminId,
        string search,
        string? cursor,
        int? limit,
        CancellationToken ct);
}
