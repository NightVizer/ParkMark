using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using ParkMark.Coordination;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Api.Contracts;
using ParkMark.Models;

namespace ParkMark.Input.Security;

/// <summary>
/// Сеансовые шаги входного слоя: выдать пару токенов, обменять refresh-токен на новую пару и выпустить новый access-токен
/// к прежнему refresh-токену.
/// </summary>
public interface ISessionTokens
{
    /// <summary>
    /// Регистрация и вход: сохраняет новый refresh-токен через координацию, затем выпускает access-токен. Это
    /// отдельный шаг после сценария: если он упадёт, учётная запись останется, а повторный вход безопасен.
    /// </summary>
    Task<TokenPairResponse> IssueAsync(Guid userId, UserRole role, CancellationToken ct);

    /// <summary>
    /// Обменивает refresh-токен на новую пару; роль берётся из ответа координации, то есть актуальная в БД. Отказ
    /// координации возвращается без выпуска access-токена.
    /// </summary>
    Task<ScenarioResult<TokenPairResponse>> RefreshAsync(string refreshToken, CancellationToken ct);

    /// <summary>
    /// Смена пароля: новый access-токен к прежнему refresh-токену текущего сеанса. Refresh-токен не проверяется и не
    /// сохраняется: его оставила или отозвала координация при смене пароля.
    /// </summary>
    TokenPairResponse ReissueAccess(Guid userId, UserRole role, string keptRefreshToken);
}

/// <inheritdoc />
internal sealed class SessionTokens(IAccessTokenIssuer accessTokens, ISessionCoordinator coordinator) : ISessionTokens
{
    private const int RefreshTokenBytes = 32;

    /// <inheritdoc />
    public async Task<TokenPairResponse> IssueAsync(Guid userId, UserRole role, CancellationToken ct)
    {
        var refreshToken = NewRefreshToken();
        await coordinator.StoreRefreshTokenAsync(userId, refreshToken, ct);
        return Pair(accessTokens.Issue(userId, role), refreshToken);
    }

    /// <inheritdoc />
    public async Task<ScenarioResult<TokenPairResponse>> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var replacement = NewRefreshToken();
        var rotated = await coordinator.RotateRefreshTokenAsync(refreshToken, replacement, ct);
        return rotated.Error is { } error
            ? ScenarioResult<TokenPairResponse>.Fail(error)
            : ScenarioResult<TokenPairResponse>.Ok(Pair(accessTokens.Issue(rotated.Data!.UserId, rotated.Data.Role), replacement));
    }

    /// <inheritdoc />
    public TokenPairResponse ReissueAccess(Guid userId, UserRole role, string keptRefreshToken) =>
        Pair(accessTokens.Issue(userId, role), keptRefreshToken);

    /// <summary>Refresh-токен: 32 случайных байта в Base64Url. Координация хранит только его хеш.</summary>
    private static string NewRefreshToken() =>
        WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(RefreshTokenBytes));

    private static TokenPairResponse Pair(AccessToken access, string refreshToken) => new()
    {
        AccessToken = access.Value,
        AccessTokenExpiresAt = access.ExpiresAt,
        RefreshToken = refreshToken
    };
}
