using System.Security.Cryptography;
using System.Text;

namespace ParkMark.Coordination.Accounts;

/// <summary>Хеш refresh-токена: SHA-256 в hex. В БД хранится только он, сам токен восстановить нельзя.</summary>
internal sealed class RefreshTokenHasher
{
    /// <summary>Возвращает хеш токена.</summary>
    public string Hash(string refreshToken)
    {
        ArgumentNullException.ThrowIfNull(refreshToken);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
    }
}
