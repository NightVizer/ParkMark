using ParkMark.Models;

namespace ParkMark.Input.Security;

/// <summary>Пользователь запроса: только ID и роль из проверенного access-токена.</summary>
public interface ICurrentUser
{
    /// <summary>ID пользователя.</summary>
    Guid UserId { get; }

    /// <summary>Роль из токена. Источник истины по роли — координация: она сверяет роль с БД.</summary>
    UserRole Role { get; }

    /// <summary>
    /// ID пользователя, если в запросе действующий access-токен, иначе <see langword="null"/>. Для открытых операций,
    /// где токен необязателен.
    /// </summary>
    Guid? OptionalUserId { get; }
}

/// <inheritdoc />
internal sealed class ClaimsCurrentUser(IHttpContextAccessor httpContext) : ICurrentUser
{
    /// <inheritdoc />
    public Guid UserId => Guid.Parse(Claim(SessionClaims.UserId));

    /// <inheritdoc />
    public UserRole Role => Enum.Parse<UserRole>(Claim(SessionClaims.Role));

    /// <inheritdoc />
    public Guid? OptionalUserId =>
        httpContext.HttpContext?.User.FindFirst(SessionClaims.UserId)?.Value is { } value ? Guid.Parse(value) : null;

    private string Claim(string type) =>
        httpContext.HttpContext?.User.FindFirst(type)?.Value
        ?? throw new InvalidOperationException($"У запроса нет claim {type}: операция доступна без входа.");
}
