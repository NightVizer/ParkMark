using Microsoft.Extensions.DependencyInjection;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>
/// Настоящий репозиторий заданий, у которого чтение выбранных заданий по идентификатору падает, как при сбое БД: так
/// задание полуночи парковки MVP падает при каждом запуске. Остальные вызовы идут в настоящий репозиторий.
/// </summary>
public sealed class FailingSchedulerReads(ISchedulerRepository inner, FailingSchedulerReads.BrokenTriggers broken)
    : ISchedulerRepository
{
    /// <summary>Задания, чтение которых падает. Один набор на приложение теста.</summary>
    public sealed class BrokenTriggers
    {
        private readonly HashSet<Guid> _ids = [];

        /// <summary>Делает чтение задания <paramref name="triggerId"/> падающим.</summary>
        public void Add(Guid triggerId)
        {
            lock (_ids)
                _ids.Add(triggerId);
        }

        /// <summary>Падает ли чтение задания.</summary>
        public bool Contains(Guid triggerId)
        {
            lock (_ids)
                return _ids.Contains(triggerId);
        }
    }

    /// <summary>Заменяет зарегистрированный репозиторий заданий обёрткой и возвращает набор падающих заданий.</summary>
    public static BrokenTriggers Install(IServiceCollection services)
    {
        var original = services.Single(descriptor => descriptor.ServiceType == typeof(ISchedulerRepository));
        var implementation = original.ImplementationType
            ?? throw new InvalidOperationException("Репозиторий заданий зарегистрирован не типом.");
        services.Remove(original);
        var broken = new BrokenTriggers();
        services.Add(new ServiceDescriptor(
            typeof(ISchedulerRepository),
            provider => new FailingSchedulerReads(
                (ISchedulerRepository)ActivatorUtilities.CreateInstance(provider, implementation), broken),
            original.Lifetime));
        return broken;
    }

    /// <inheritdoc />
    public Task AddAsync(ScheduledTrigger scheduledTrigger, CancellationToken ct = default) =>
        inner.AddAsync(scheduledTrigger, ct);

    /// <inheritdoc />
    public Task<ScheduledTrigger?> GetByIdAsync(Guid triggerId, CancellationToken ct = default) =>
        broken.Contains(triggerId)
            ? throw new InvalidOperationException($"Сбой чтения задания {triggerId}.")
            : inner.GetByIdAsync(triggerId, ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<ScheduledTrigger>> GetByJobTypeAsync(SchedulerJobType jobType, CancellationToken ct = default) =>
        inner.GetByJobTypeAsync(jobType, ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<ScheduledTrigger>> GetBySchedulerStatusAsync(SchedulerStatus status, CancellationToken ct = default) =>
        inner.GetBySchedulerStatusAsync(status, ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<ScheduledTrigger>> GetDueAsync(
        SchedulerJobType jobType, DateTimeOffset now, int? limit = null, CancellationToken ct = default) =>
        inner.GetDueAsync(jobType, now, limit, ct);

    /// <inheritdoc />
    public Task ReplaceBookingDeadlineAsync(ScheduledTrigger previous, ScheduledTrigger next, CancellationToken ct = default) =>
        inner.ReplaceBookingDeadlineAsync(previous, next, ct);

    /// <inheritdoc />
    public Task<ScheduledTrigger?> GetPendingBookingDeadlineAsync(Guid bookingId, CancellationToken ct = default) =>
        inner.GetPendingBookingDeadlineAsync(bookingId, ct);

    /// <inheritdoc />
    public Task<ScheduledTrigger?> GetPendingBookingReminderAsync(Guid bookingId, CancellationToken ct = default) =>
        inner.GetPendingBookingReminderAsync(bookingId, ct);
}
