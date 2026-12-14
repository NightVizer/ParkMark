using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Notifications;

/// <summary>
/// Push-подписки устройств в транзакции вызывающего сценария. Потребители — подписка и отписка устройства и выход из
/// сеанса: правило подписки в одном месте.
/// </summary>
internal sealed class PushSubscriptionStore(IPushSubscriptionRepository subscriptions)
{
    /// <summary>
    /// Подписывает устройство: новый адрес — новая подписка; своя активная — без изменений; адрес другого пользователя
    /// или отозванная подписка переходит к <paramref name="userId"/> с новыми ключами, второй строки не появляется.
    /// </summary>
    public async Task AttachAsync(Guid userId, PushSubscriptionCommand command, DateTimeOffset at, CancellationToken ct)
    {
        var existing = await subscriptions.GetByEndpointAsync(command.Endpoint, ct);
        if (existing is null)
        {
            await subscriptions.AddAsync(
                new PushSubscription(userId, command.Endpoint, command.P256dh, command.Auth, at), ct);
            return;
        }

        if (existing.UserId == userId && existing.IsActive())
            return;

        existing.ReassignTo(userId, command.P256dh, command.Auth, at);
    }

    /// <summary>Отзывает подписку устройства, если она принадлежит <paramref name="userId"/>; чужую или неизвестную пропускает.</summary>
    public async Task<bool> RevokeOwnAsync(Guid userId, string endpoint, DateTimeOffset at, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return false;

        var existing = await subscriptions.GetByEndpointAsync(endpoint, ct);
        if (existing is null || existing.UserId != userId || existing.RevokedAt is not null)
            return false;

        existing.Revoke(at);
        return true;
    }
}
