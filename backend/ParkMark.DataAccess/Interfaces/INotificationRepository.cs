using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface INotificationRepository
{
    /// <summary>Добавляет уведомление для сохранения при фиксации транзакции.</summary>
    Task AddAsync(Notification notification, CancellationToken ct = default);

    /// <summary>Возвращает уведомление по идентификатору или <see langword="null"/>, если оно отсутствует.</summary>
    Task<Notification?> GetByIdAsync(Guid notificationId, CancellationToken ct = default);

    /// <summary>Возвращает уведомления указанного типа.</summary>
    Task<IReadOnlyList<Notification>> GetByNotificationTypeAsync(
        NotificationType notificationType, CancellationToken ct = default);

    /// <summary>Возвращает страницу уведомлений указанного получателя.</summary>
    Task<RepositoryPage<Notification>> GetByUserIdAsync(
        Guid userId, string? cursor, int limit, CancellationToken ct = default);

    /// <summary>Подсчитывает уведомления пользователя, у которых ещё не зафиксировано прочтение.</summary>
    Task<int> CountUnreadByUserIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Проверяет, есть ли у получателя уведомление с этим ключом дедупликации: повтор события уведомления не создаёт.
    /// </summary>
    Task<bool> ExistsByDedupKeyAsync(Guid userId, string dedupKey, CancellationToken ct = default);

    /// <summary>Возвращает уведомления, связанные с указанной записью истории.</summary>
    Task<IReadOnlyList<Notification>> GetByHistoryIdAsync(Guid historyId, CancellationToken ct = default);
}
