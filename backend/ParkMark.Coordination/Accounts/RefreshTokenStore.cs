using System.Security.Cryptography;
using System.Text;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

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

/// <summary>Refresh-токены в транзакции вызывающего сценария; наружу токен виден только как строка клиента.</summary>
internal sealed class RefreshTokenStore(IRefreshTokenRepository tokens, RefreshTokenHasher hasher)
{
    /// <summary>Сохраняет хеш выданного токена.</summary>
    public async Task<RefreshToken> AddAsync(Guid userId, string refreshToken, DateTimeOffset now, CancellationToken ct)
    {
        var token = new RefreshToken(userId, hasher.Hash(refreshToken), now);
        await tokens.AddAsync(token, ct);
        return token;
    }

    /// <summary>Находит запись токена, в том числе отозванного, или <see langword="null"/>.</summary>
    public Task<RefreshToken?> FindAsync(string refreshToken, CancellationToken ct) =>
        tokens.GetByHashAsync(hasher.Hash(refreshToken), ct);

    /// <summary>Отзывает все действующие токены пользователя, кроме <paramref name="exceptTokenId"/>.</summary>
    public async Task RevokeActiveAsync(Guid userId, Guid? exceptTokenId, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var token in await tokens.GetActiveByUserIdAsync(userId, ct))
        {
            if (token.Id != exceptTokenId)
                token.Revoke(now);
        }
    }
}
