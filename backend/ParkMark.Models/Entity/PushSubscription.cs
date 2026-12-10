namespace ParkMark.Models.Entity;

public class PushSubscription
{
    public Guid Id { get; }

    public Guid? UserId { get; private set; }

    public string? Endpoint { get; private set; }

    public string? P256dh { get; private set; }

    public string? Auth { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>Создаёт push-подписку пользователя с адресом доставки и ключами устройства.</summary>
    private PushSubscription() { }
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
