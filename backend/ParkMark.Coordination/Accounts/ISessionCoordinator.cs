using ParkMark.Models;

namespace ParkMark.Coordination.Accounts;

/// <summary>
/// Сеанс: refresh-токены и сверка роли. Токены хранятся только хешем. Потребители — служба выдачи токенов и выход
/// из сеанса во входном слое.
/// </summary>
public interface ISessionCoordinator
{
    /// <summary>Сохраняет выданный пользователю refresh-токен.</summary>
    Task StoreRefreshTokenAsync(Guid userId, string refreshToken, CancellationToken ct);

    /// <summary>
    /// Обменивает действующий refresh-токен на <paramref name="newRefreshToken"/> и возвращает пользователя с ролью
    /// из БД. Предъявление токена, заменённого раньше окна терпимости (<c>Coordination:RefreshTokenReuseGrace</c>,
    /// по умолчанию 30 секунд), — признак кражи: отзываются все токены пользователя. Повтор внутри окна просто отклоняется.
    /// </summary>
    Task<ScenarioResult<SessionUserView>> RotateRefreshTokenAsync(
        string refreshToken,
        string newRefreshToken,
        CancellationToken ct);

    /// <summary>Отзывает refresh-токен; неизвестный или уже отозванный токен пропускается.</summary>
    Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken ct);

    /// <summary>
    /// Завершает сеанс: отзывает refresh-токен и, если передан <paramref name="pushEndpoint"/>, push-подписку этого
    /// устройства. <paramref name="userId"/> — вошедший пользователь, если access-токен действует, иначе
    /// <see langword="null"/>. Без вошедшего пользователя сеанс определяется по действующему refresh-токену; уже
    /// отозванный или заменённый токен ничего не отзывает. С вошедшим пользователем отзываются его токен и его
    /// подписка; чужой токен — ничего не отзывается, неизвестный — отзывается только подписка. Чужая подписка
    /// пропускается.
    /// </summary>
    Task LogoutAsync(Guid? userId, string refreshToken, string? pushEndpoint, CancellationToken ct);

    /// <summary>Возвращает текущую роль пользователя или <see langword="null"/>, если пользователя нет.</summary>
    Task<UserRole?> GetCurrentRoleAsync(Guid userId, CancellationToken ct);
}
