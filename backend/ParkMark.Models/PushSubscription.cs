namespace ParkMark.Models;

public class PushSubscription
{
    private Guid Id { get; }

    private Guid? UserId { get; set; }

    private string? Endpoint { get; set; }

    private string? P256dh { get; set; }

    private string? Auth { get; set; }

    private DateTimeOffset CreatedAt { get; set; }

    private DateTimeOffset? RevokedAt { get; set; }

    /// <summary>Создаёт push-подписку пользователя с адресом доставки и ключами устройства.</summary>
    public PushSubscription(Guid userId, string endpoint, string p256dh, string auth, DateTimeOffset createdAt)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор пользователя.", nameof(userId));
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(p256dh);
        ArgumentException.ThrowIfNullOrWhiteSpace(auth);

        Id = Guid.NewGuid();
        UserId = userId;
        Endpoint = endpoint;
        P256dh = p256dh;
        Auth = auth;
        CreatedAt = createdAt;
    }

    /// <summary>Проверяет, что подписка не отозвана и содержит получателя, адрес доставки и ключи.</summary>
    public bool IsActive() =>
        RevokedAt is null
        && UserId is { } userId && userId != Guid.Empty
        && !string.IsNullOrWhiteSpace(Endpoint)
        && !string.IsNullOrWhiteSpace(P256dh)
        && !string.IsNullOrWhiteSpace(Auth);

    /// <summary>Записывает первое время отзыва push-подписки.</summary>
    public void Revoke(DateTimeOffset at)
    {
        if (RevokedAt is not null)
            return;
        if (at < CreatedAt)
            throw new ArgumentOutOfRangeException(nameof(at), "Отзыв не может предшествовать созданию подписки.");

        RevokedAt = at;
    }
}
