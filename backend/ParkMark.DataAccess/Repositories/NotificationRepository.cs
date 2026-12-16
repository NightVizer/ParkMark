using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;
using System.Globalization;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace ParkMark.DataAccess.Repositories;

public class NotificationRepository : INotificationRepository
{
    private readonly ParkMarkDbContext _parkMarkDbContext;

    public NotificationRepository(ParkMarkDbContext parkMarkDbContext)
        => _parkMarkDbContext = parkMarkDbContext;
    public async Task AddAsync(Notification notification, CancellationToken ct = default)
    {
        await _parkMarkDbContext.Notifications.AddAsync(notification, ct);
    }

    public async Task<Notification?> GetByIdAsync(Guid notificationId, CancellationToken ct = default)
    {
        var notification = await _parkMarkDbContext.Notifications.FirstOrDefaultAsync(x => x.Id ==  notificationId, ct);
        if (notification is null)
            return null;
        return notification;
    }

    public async Task<IReadOnlyList<Notification>> GetByNotificationTypeAsync(
        NotificationType notificationType, CancellationToken ct = default)
    {
        var notificationList = _parkMarkDbContext.Notifications.Where(x => x.Type == notificationType);
        return await notificationList.ToListAsync(ct);
    }

    public async Task<RepositoryPage<Notification>> GetByUserIdAsync(
    Guid userId, string? cursor, int limit, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        var query = _parkMarkDbContext.Notifications
            .Where(x => x.UserId == userId);

        if (cursor is not null)
        {
            var parts = cursor.Split('|', 2);
            if (parts.Length != 2
                || !DateTimeOffset.TryParseExact(
                    parts[0], "O", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var createdAt)
                || !Guid.TryParseExact(parts[1], "D", out var id))
            {
                throw new ArgumentException("Некорректный курсор уведомлений.", nameof(cursor));
            }

            var cursorCreatedAt = createdAt.ToUniversalTime();
            query = query.Where(x => EF.Functions.LessThan(
                ValueTuple.Create(x.CreatedAt, x.Id),
                ValueTuple.Create(cursorCreatedAt, id)));
        }

        var fetchCount = limit == int.MaxValue ? limit : limit + 1;
        var notifications = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Take(fetchCount)
            .ToListAsync(ct);

        if (notifications.Count <= limit)
            return new RepositoryPage<Notification>(notifications, null);

        notifications.RemoveAt(limit);
        var last = notifications[^1];
        var nextCursor = string.Create(
            CultureInfo.InvariantCulture, $"{last.CreatedAt:O}|{last.Id:D}");

        return new RepositoryPage<Notification>(notifications, nextCursor);
    }

    public Task<int> CountUnreadByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        return _parkMarkDbContext.Notifications.CountAsync(x => x.UserId == userId && x.ReadAt == null, ct);
    }

    /// <inheritdoc />
    public Task<bool> ExistsByDedupKeyAsync(Guid userId, string dedupKey, CancellationToken ct = default) =>
        _parkMarkDbContext.Notifications.AnyAsync(x => x.UserId == userId && x.DedupKey == dedupKey, ct);

    public async Task<IReadOnlyList<Notification>> GetByHistoryIdAsync(Guid historyId, CancellationToken ct = default)
    {
        var historyList = _parkMarkDbContext.Notifications.Where(x => x.HistoryId == historyId);
        return await historyList.ToListAsync(ct);
    }
}
