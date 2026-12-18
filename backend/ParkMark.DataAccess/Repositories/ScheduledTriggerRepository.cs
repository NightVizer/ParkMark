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
        SchedulerJobType jobType, DateTimeOffset now, int? limit = null, CancellationToken ct = default)
    {
        var nowUTC = now.ToUniversalTime();

        var due = _parkMarkDbContext.ScheduledTriggers
            .Where(x => x.JobType == jobType && x.Status == SchedulerStatus.Pending
                && x.RunAt <= nowUTC && (x.RetryAfter == null || x.RetryAfter <= nowUTC)
                && (x.DeliveryLeaseUntil == null || x.DeliveryLeaseUntil <= nowUTC))
            .OrderBy(x => x.RetryAfter ?? x.RunAt)
            .ThenBy(x => x.RunAt);
        return await (limit is { } max ? due.Take(max) : due).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task ReplaceBookingDeadlineAsync(
        ScheduledTrigger previous, ScheduledTrigger next, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(next);
        if (previous.JobType != SchedulerJobType.BookingDeadline || next.JobType != SchedulerJobType.BookingDeadline)
            throw new ArgumentException("Заменить можно только задание срока брони заданием срока брони.");
        if (previous.TargetId != next.TargetId)
            throw new ArgumentException("Новое задание должно относиться к той же брони.", nameof(next));
        if (previous.Status == SchedulerStatus.Pending)
            throw new InvalidOperationException("Прежнее задание срока нужно закрыть до замены.");

        var status = previous.Status;
        await _parkMarkDbContext.ScheduledTriggers
            .Where(x => x.Id == previous.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Status, status), ct);
        _parkMarkDbContext.Entry(previous).State = EntityState.Unchanged;
        await _parkMarkDbContext.ScheduledTriggers.AddAsync(next, ct);
    }

    /// <inheritdoc />
    public Task<ScheduledTrigger?> GetPendingBookingDeadlineAsync(Guid bookingId, CancellationToken ct = default) =>
        GetPendingForBookingAsync(SchedulerJobType.BookingDeadline, bookingId, ct);

    /// <inheritdoc />
    public Task<ScheduledTrigger?> GetPendingBookingReminderAsync(Guid bookingId, CancellationToken ct = default) =>
        GetPendingForBookingAsync(SchedulerJobType.BookingReminder, bookingId, ct);

    private async Task<ScheduledTrigger?> GetPendingForBookingAsync(
        SchedulerJobType jobType, Guid bookingId, CancellationToken ct)
    {
        // Задание, добавленное в этой транзакции, в БД ещё не сохранено: сначала ищем среди отслеживаемых.
        var added = _parkMarkDbContext.ScheduledTriggers.Local.FirstOrDefault(x =>
            x.JobType == jobType
            && x.Status == SchedulerStatus.Pending
            && x.TargetId == bookingId
            && _parkMarkDbContext.Entry(x).State == EntityState.Added);
        if (added is not null)
            return added;

        var stored = await _parkMarkDbContext.ScheduledTriggers.FirstOrDefaultAsync(
            x => x.JobType == jobType
            && x.Status == SchedulerStatus.Pending
            && EF.Property<Guid?>(x, "_bookingId") == bookingId, ct);
        // Отслеживаемое задание, которое модель уже закрыла, в БД ещё ожидающее: для транзакции его нет.
        return stored is { Status: SchedulerStatus.Pending } ? stored : null;
    }
}
