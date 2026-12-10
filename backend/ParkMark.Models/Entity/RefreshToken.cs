namespace ParkMark.Models.Entity;

public class RefreshToken
{
    public Guid Id { get; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public Guid? ReplacedById { get; private set; }

    /// <summary>Создаёт запись токена пользователя с готовым хешем и временем создания в UTC.</summary>
    public RefreshToken(Guid userId, string tokenHash, DateTimeOffset createdAt)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор пользователя.", nameof(userId));

        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        Id = Guid.NewGuid();
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public void Revoke(DateTimeOffset at)
    {
        if (RevokedAt is not null)
            return;

        if(at < CreatedAt)
            throw new ArgumentOutOfRangeException(
                nameof(at), "Отзыв не может предшествовать созданию токена.");

        RevokedAt = at.ToUniversalTime();
    }

    public void ReplaceWith(RefreshToken replacement, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(replacement);

        if (RevokedAt is not null)
            throw new InvalidOperationException("Токен уже отозван.");

        if (replacement.UserId != UserId)
            throw new ArgumentException(
                "Новый токен должен принадлежать тому же пользователю.", nameof(replacement));

        if (replacement.Id == Id)
            throw new ArgumentException(
                "Токен нельзя заменить им самим.", nameof(replacement));

        Revoke(at);
        ReplacedById = replacement.Id;
    }
}
