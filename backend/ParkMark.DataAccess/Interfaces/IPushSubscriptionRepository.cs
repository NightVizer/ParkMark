using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface IPushSubscriptionRepository
{
    /// <summary>Добавляет push-подписку устройства для сохранения при фиксации транзакции.</summary>
    Task AddAsync(PushSubscription pushSubscription, CancellationToken ct = default);

    /// <summary>Возвращает push-подписку по идентификатору или <see langword="null"/>, если она отсутствует.</summary>
    Task<PushSubscription?> GetByIdAsync(Guid pushSubscriptionId, CancellationToken ct = default);

    /// <summary>Возвращает push-подписку по адресу доставки устройства или <see langword="null"/>, если она отсутствует.</summary>
    Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct = default);

    /// <summary>Возвращает активные push-подписки устройств указанного пользователя.</summary>
    Task<IReadOnlyList<PushSubscription>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default);
}
