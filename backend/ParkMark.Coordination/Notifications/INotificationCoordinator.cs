namespace ParkMark.Coordination.Notifications;

/// <summary>
/// Уведомления сотрудника и доставка push: список, число непрочитанных, открытие и прочтение, подписка устройства и
/// повторы доставки. Чужое или неизвестное уведомление — <see cref="CoordinationErrorCodes.NotificationNotFound"/>.
/// Потребители — контроллеры уведомлений и push-подписок, «Запуск по времени» повторов доставки.
/// </summary>
public interface INotificationCoordinator
{
    /// <summary>
    /// Свои уведомления, новые первыми, со ссылкой на бронь и место. Без <paramref name="limit"/> на странице 20
    /// уведомлений, больше 100 не бывает. Размер страницы меньше 1 или испорченный курсор —
    /// <see cref="CoordinationErrorCodes.ValidationFailed"/>.
    /// </summary>
    Task<ScenarioResult<PageView<NotificationView>>> ListAsync(
        Guid userId,
        string? cursor,
        int? limit,
        CancellationToken ct);

    /// <summary>Число своих непрочитанных уведомлений.</summary>
    Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct);

    /// <summary>Своё уведомление; чужое или неизвестное — <see cref="CoordinationErrorCodes.NotificationNotFound"/>.</summary>
    Task<ScenarioResult<NotificationView>> GetAsync(Guid userId, Guid notificationId, CancellationToken ct);

    /// <summary>
    /// Отмечает своё уведомление прочитанным. Повтор безопасен: сохраняется первое время прочтения. Чужое или
    /// неизвестное — <see cref="CoordinationErrorCodes.NotificationNotFound"/>.
    /// </summary>
    Task<ScenarioResult> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct);

    /// <summary>
    /// Подписывает устройство на push. Новый адрес доставки — новая подписка; своя активная с теми же ключами — без
    /// изменений; своя с новыми ключами, адрес другого пользователя или отозванная подписка переходит к
    /// <paramref name="userId"/> с новыми ключами. Пустой адрес или ключ — <see cref="CoordinationErrorCodes.ValidationFailed"/>.
    /// </summary>
    Task<ScenarioResult> SubscribeAsync(Guid userId, PushSubscriptionCommand command, CancellationToken ct);

    /// <summary>Отписывает своё устройство; чужая или неизвестная подписка не трогается.</summary>
    Task RevokeSubscriptionAsync(Guid userId, string endpoint, CancellationToken ct);

    /// <summary>
    /// «Запуск по времени»: обрабатывает наступившие повторы доставки пачкой, каждую попытку в своей транзакции. Ошибка
    /// попытки журналируется, задание повтора остаётся ожидающим и выполнится при следующем запуске.
    /// </summary>
    Task<DueRunReport> ProcessDueRetriesAsync(CancellationToken ct);
}
