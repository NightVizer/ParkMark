using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface IRefreshTokenRepository
{
    /// <summary>Добавляет запись токена для сохранения при фиксации транзакции.</summary>
    Task AddAsync(RefreshToken refreshToken, CancellationToken ct = default);

    /// <summary>Ищет запись по хешу, включая отозванные токены. Возвращает <see langword="null"/>, если запись отсутствует.</summary>
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>Возвращает действующие, то есть не отозванные, токены пользователя.</summary>
    Task<IReadOnlyList<RefreshToken>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default);
}
