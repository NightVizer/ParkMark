using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace ParkMark.Input.Security;

/// <summary>
/// Настройки access-токена из секции «Jwt». Ключ подписи задаётся только в user-secrets или переменной окружения
/// <c>Jwt__SigningKey</c>; без него приложение не стартует.
/// </summary>
internal sealed class JwtOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Jwt";

    /// <summary>Наименьшая длина ключа подписи HMAC-SHA256 в байтах UTF-8: 256 бит.</summary>
    public const int MinimumSigningKeyBytes = 32;

    /// <summary>Издатель токена.</summary>
    public string Issuer { get; set; } = "ParkMark";

    /// <summary>Аудитория токена.</summary>
    public string Audience { get; set; } = "ParkMark";

    /// <summary>Ключ подписи HMAC-SHA256, не короче 256 бит в UTF-8.</summary>
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Срок действия access-токена.</summary>
    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Ключ подписи для выпуска и проверки токенов.</summary>
    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));

    /// <summary>Ключ задан и не короче 256 бит.</summary>
    public bool HasStrongSigningKey() =>
        !string.IsNullOrWhiteSpace(SigningKey) && Encoding.UTF8.GetByteCount(SigningKey) >= MinimumSigningKeyBytes;
}
