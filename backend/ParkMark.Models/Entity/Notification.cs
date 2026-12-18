namespace ParkMark.Models.Entity;

public class Notification
{
    public Guid Id { get; }

    public Guid UserId { get; private set; }

    public Guid? HistoryId { get; private set; }

    public NotificationType Type { get; private set; }

    public NotificationStatus Status { get; private set; }

    public string Title { get; private set; }

    public string Body { get; private set; }

    public string? Reason { get; private set; }

    public string DedupKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? PushExpiresAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public int DeliveryAttempt { get; private set; }

    /// <summary>Создаёт ожидающее отправки уведомление с получателем, содержимым и ключом устранения дублей.</summary>
    public Notification(
        Guid userId,
        NotificationType type,
        string title,
        string body,
        string dedupKey,
        DateTimeOffset createdAt,
        Guid? historyId = null,
        string? reason = null,
        DateTimeOffset? pushExpiresAt = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор получателя.", nameof(userId));
        if (historyId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор записи истории.", nameof(historyId));
        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(type));
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        ArgumentException.ThrowIfNullOrWhiteSpace(dedupKey);

        Id = Guid.NewGuid();
        UserId = userId;
        HistoryId = historyId;
        Type = type;
        Status = NotificationStatus.Pending;
        Title = title;
        Body = body;
        Reason = reason;
        PushExpiresAt = pushExpiresAt?.ToUniversalTime();
        DedupKey = dedupKey;
        CreatedAt = createdAt;
    }

    /// <summary>Записывает время отправки и переводит ожидающее уведомление в статус отправленного или прочитанного.</summary>
    public void MarkSent(DateTimeOffset at)
    {
        if (Status != NotificationStatus.Pending)
            return;

        EnsureAtOrAfterCreation(at);
        SentAt = at;
        Status = IsRead() ? NotificationStatus.Read : NotificationStatus.Sent;
    }

    /// <summary>Учитывает неудачную попытку доставки ожидающего уведомления и возвращает число таких попыток.</summary>
    public int RegisterFailedAttempt()
    {
        if (Status == NotificationStatus.Pending)
            DeliveryAttempt = checked(DeliveryAttempt + 1);

        return DeliveryAttempt;
    }

    /// <summary>Переводит ожидающее отправки уведомление в статус недоставленного.</summary>
    public void MarkUndelivered()
    {
        if (Status == NotificationStatus.Pending)
            Status = NotificationStatus.Undelivered;
    }

    /// <summary>Записывает первое время прочтения и обновляет статус отправленного уведомления.</summary>
    public void MarkRead(DateTimeOffset at)
    {
        if (IsRead())
            return;

        EnsureAtOrAfterCreation(at);
        ReadAt = at;
        if (Status == NotificationStatus.Sent)
            Status = NotificationStatus.Read;
    }

    /// <summary>Проверяет, зафиксировано ли время прочтения уведомления.</summary>
    public bool IsRead() => ReadAt.HasValue;

    /// <summary>Отклоняет время действия, если оно предшествует созданию уведомления.</summary>
    private void EnsureAtOrAfterCreation(DateTimeOffset at)
    {
        if (at < CreatedAt)
            throw new ArgumentOutOfRangeException(nameof(at), "Время действия не может предшествовать созданию уведомления.");
    }
}
