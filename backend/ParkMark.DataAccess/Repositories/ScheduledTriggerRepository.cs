using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class ScheduledTriggerRepository : ISchedulerRepository
{
    private readonly ParkMarkDbContext _parkMarkDbContext;

    public ScheduledTriggerRepository(ParkMarkDbContext parkMarkDbContext)
        => _parkMarkDbContext = parkMarkDbContext;

    public async Task AddAsync(ScheduledTrigger scheduledTrigger, CancellationToken ct = default)
    {
        await _parkMarkDbContext.ScheduledTriggers.AddAsync(scheduledTrigger, ct);
    }

    public async Task<ScheduledTrigger?> GetByIdAsync(Guid triggerId, CancellationToken ct = default)
    {
        var schedulerTrigger = await _parkMarkDbContext.ScheduledTriggers.FirstOrDefaultAsync(x => x.Id == triggerId, ct);
        if (schedulerTrigger is null)
            return null;
        return schedulerTrigger;
    }

    public async Task<IReadOnlyList<ScheduledTrigger>> GetByJobTypeAsync(SchedulerJobType jobType, CancellationToken ct = default)
    {
        var jobTypeList = _parkMarkDbContext.ScheduledTriggers.Where(x => x.JobType == jobType);
        return await jobTypeList.ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ScheduledTrigger>> GetBySchedulerStatusAsync(SchedulerStatus status, CancellationToken ct = default)
    {
        var statusList = _parkMarkDbContext.ScheduledTriggers.Where(x => x.Status == status);
        return await statusList.ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ScheduledTrigger>> GetDueAsync(
        SchedulerJobType jobType, DateTimeOffset now, CancellationToken ct = default)
    {
        var nowUTC = now.ToUniversalTime();

        return await _parkMarkDbContext.ScheduledTriggers
            .Where(x => x.JobType == jobType && x.Status == SchedulerStatus.Pending
            && x.RunAt <= nowUTC).OrderBy(x => x.RunAt).ToListAsync(ct);
    }

    /// <inheritdoc />
    public Task<ScheduledTrigger?> GetPendingBookingDeadlineAsync(Guid bookingId, CancellationToken ct = default)
    {
        return _parkMarkDbContext.ScheduledTriggers.FirstOrDefaultAsync(
            x => x.JobType == SchedulerJobType.BookingDeadline
            && x.Status == SchedulerStatus.Pending
            && EF.Property<Guid?>(x, "_bookingId") == bookingId, ct);
    }
}
