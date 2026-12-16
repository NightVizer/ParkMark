using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ParkMark.Models;

namespace ParkMark.Input.Security;

/// <summary>Access-токен и момент, когда он перестаёт действовать.</summary>
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>Выпускает access-токены.</summary>
internal interface IAccessTokenIssuer
{
    /// <summary>Выпускает access-токен пользователя с ролью.</summary>
    AccessToken Issue(Guid userId, UserRole role);
}

/// <summary>
/// Access-токен — JWT с подписью HMAC-SHA256 и claims <c>sub</c> (ID пользователя), <c>role</c> и <c>jti</c>. Время
/// выпуска и срок берутся из <see cref="TimeProvider"/> приложения.
/// </summary>
internal sealed class JwtAccessTokenIssuer(IOptions<JwtOptions> options, TimeProvider time) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    /// <inheritdoc />
    public AccessToken Issue(Guid userId, UserRole role)
    {
        var settings = options.Value;
        var now = time.GetUtcNow();
        // В JWT срок хранится в целых секундах: клиенту отдаётся тот же момент, что записан в токене.
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds((now + settings.AccessTokenLifetime).ToUnixTimeSeconds());

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = userId.ToString(),
                [SessionClaims.Role] = role.ToString(),
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N")
            },
            SigningCredentials = new SigningCredentials(settings.CreateSigningKey(), SecurityAlgorithms.HmacSha256)
        });
        return new AccessToken(token, expiresAt);
    }
}

/// <summary>Имена claims access-токена.</summary>
internal static class SessionClaims
{
    /// <summary>ID пользователя.</summary>
    public const string UserId = JwtRegisteredClaimNames.Sub;

    /// <summary>Роль пользователя: имя значения <see cref="UserRole"/>.</summary>
    public const string Role = "role";
}
