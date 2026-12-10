using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly ParkMarkDbContext _parkMarkDbContext;

    public RefreshTokenRepository(ParkMarkDbContext parkMarkDbContext)
        => _parkMarkDbContext = parkMarkDbContext;

    public async Task AddAsync(RefreshToken refreshToken, CancellationToken ct = default)
    {
        await _parkMarkDbContext.RefreshTokens.AddAsync(refreshToken, ct);
    }

    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        return _parkMarkDbContext.RefreshTokens.FirstOrDefaultAsync(x => x.TokenHash == tokenHash, ct);
    }
}
