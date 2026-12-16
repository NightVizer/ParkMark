using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class AdminQuestionRepository : IAdminQuestionRepository
{
    private readonly ParkMarkDbContext _parkMarkDbContext;

    public AdminQuestionRepository(ParkMarkDbContext parkMarkDbContext)
        => _parkMarkDbContext = parkMarkDbContext;

    /// <inheritdoc />
    public async Task AddAsync(AdminQuestion question, CancellationToken ct = default)
    {
        await _parkMarkDbContext.AdminQuestions.AddAsync(question, ct);
    }

    /// <inheritdoc />
    public Task<AdminQuestion?> GetByIdAsync(Guid questionId, CancellationToken ct = default)
    {
        return _parkMarkDbContext.AdminQuestions.FirstOrDefaultAsync(x => x.Id == questionId, ct);
    }

    /// <inheritdoc />
    public Task<AdminQuestion?> GetOpenBySpotIdAsync(Guid spotId, CancellationToken ct = default)
    {
        return _parkMarkDbContext.AdminQuestions
            .FirstOrDefaultAsync(x => x.SpotId == spotId && x.ClosedAt == null, ct);
    }
}
