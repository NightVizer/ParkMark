using Microsoft.Extensions.Options;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Accounts;

/// <summary>Сценарии сеанса. Токены и адреса доставки push в журнал не пишутся.</summary>
internal sealed class SessionCoordinator(
    ScenarioRunner runner,
    IUserRepository users,
    RefreshTokenStore refreshTokens,
    PushSubscriptionStore pushSubscriptions,
    IOptions<CoordinationOptions> options,
    IAppLogger<SessionCoordinator> log) : ISessionCoordinator
{
    /// <inheritdoc />
    public Task StoreRefreshTokenAsync(Guid userId, string refreshToken, CancellationToken ct) =>
        runner.RunAsync("sessions.store-refresh-token", async (scope, token) =>
        {
            await refreshTokens.AddAsync(userId, refreshToken, scope.Now, token);
            return ScenarioResult.Ok();
        }, ct);

    /// <inheritdoc />
    public Task<ScenarioResult<SessionUserView>> RotateRefreshTokenAsync(
        string refreshToken,
        string newRefreshToken,
        CancellationToken ct) =>
        runner.RunAsync<SessionUserView>("sessions.rotate-refresh-token", async (scope, token) =>
        {
            var current = await refreshTokens.FindAsync(refreshToken, token);
            if (current is null)
                return ScenarioResult<SessionUserView>.Fail(CoordinationErrorCodes.InvalidRefreshToken);

            if (current.RevokedAt is { } revokedAt)
            {
                if (current.ReplacedById is not null)
                {
                    if (scope.Now - revokedAt <= options.Value.RefreshTokenReuseGrace)
                    {
                        // Только что заменённый токен: оборванный ответ или вторая вкладка, а не кража. Отказ без
                        // отзыва остальных токенов, новая пара из первой ротации продолжает работать.
                        log.Log(LogSeverity.Info, new LogEntry(
                            "sessions.replaced-token-reused-in-grace",
                            "Повтор только что заменённого refresh-токена в окне терпимости: остальные токены не отозваны"));
                    }
                    else
                    {
                        // Заменённый токен предъявлен снова — его, скорее всего, украли: отзываем все токены
                        // пользователя и сохраняем отзыв вместе с отказом.
                        await refreshTokens.RevokeActiveAsync(current.UserId, exceptTokenId: null, scope.Now, token);
                        scope.KeepOnDenial();
                        log.Log(LogSeverity.Warning, new LogEntry(
                            "sessions.replaced-token-reused",
                            "Предъявлен уже заменённый refresh-токен: все токены пользователя отозваны"));
                    }
                }

                return ScenarioResult<SessionUserView>.Fail(CoordinationErrorCodes.InvalidRefreshToken);
            }

            var user = await users.GetByIdAsync(current.UserId, token);
            if (user is null)
                return ScenarioResult<SessionUserView>.Fail(CoordinationErrorCodes.InvalidRefreshToken);

            var replacement = await refreshTokens.AddAsync(user.Id, newRefreshToken, scope.Now, token);
            current.ReplaceWith(replacement, scope.Now);
            return ScenarioResult<SessionUserView>.Ok(new SessionUserView(user.Id, user.Role));
        }, ct);

    /// <inheritdoc />
    public Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken ct) =>
        runner.RunAsync("sessions.revoke-refresh-token", async (scope, token) =>
        {
            var current = await refreshTokens.FindAsync(refreshToken, token);
            current?.Revoke(scope.Now);
            return ScenarioResult.Ok();
        }, ct);

    /// <inheritdoc />
    public Task LogoutAsync(Guid? userId, string refreshToken, string? pushEndpoint, CancellationToken ct) =>
        runner.RunAsync("sessions.logout", async (scope, token) =>
        {
            var current = await refreshTokens.FindAsync(refreshToken, token);
            if (OwnerToLogOut(userId, current) is not { } ownerId)
                return ScenarioResult.Ok();

            current?.Revoke(scope.Now);
            if (pushEndpoint is not null)
                await pushSubscriptions.RevokeOwnAsync(ownerId, pushEndpoint, scope.Now, token);

            return ScenarioResult.Ok();
        }, ct);

    /// <summary>
    /// Чей сеанс завершается: владелец токена, если вошедшего пользователя нет и токен действует; вошедший
    /// пользователь, если токен его или неизвестен. Иначе — никто: чужой токен или старый токен без входа.
    /// </summary>
    private static Guid? OwnerToLogOut(Guid? caller, RefreshToken? token) => (caller, token) switch
    {
        (null, { RevokedAt: null }) => token.UserId,
        (null, _) => null,
        ({ } user, null) => user,
        ({ } user, _) => token.UserId == user ? user : null
    };

    /// <inheritdoc />
    public async Task<UserRole?> GetCurrentRoleAsync(Guid userId, CancellationToken ct) =>
        (await users.GetByIdAsync(userId, ct))?.Role;
}
