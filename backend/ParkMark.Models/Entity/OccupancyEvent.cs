namespace ParkMark.Models.Entity;

public class OccupancyEvent
{
    public Guid Id { get; }

    public Guid? UserId { get; private set; }

    public Guid SpotId { get; private set; }

    public OccupancyStatus Status { get; private set; }

    public OccupancySource Source { get; private set; }

    public SyncResult? SyncResult { get; private set; }

    public Guid ClientEventId { get; private set; }

    public DateTimeOffset DeviceCreatedAt { get; private set; }

    public DateTimeOffset ServerReceivedAt { get; private set; }

    public DateTimeOffset? ResultRecordedAt { get; private set; }

    /// <summary>Код причины первого результата, например код отказа или офлайн-конфликта; у принятой отметки может не быть.</summary>
    public string? ReasonCode { get; private set; }

    /// <summary>Создаёт событие занятия или освобождения места со временем на устройстве и сервере.</summary>
    private OccupancyEvent(Guid id)
    {
        Id = id;
    }
    public OccupancyEvent(
        Guid userId,
        Guid spotId,
        OccupancyStatus status,
        OccupancySource source,
        Guid clientEventId,
        DateTimeOffset deviceCreatedAt,
        DateTimeOffset serverReceivedAt)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор пользователя.", nameof(userId));
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
        if (clientEventId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор события на устройстве.", nameof(clientEventId));
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));
        if (!Enum.IsDefined(source))
            throw new ArgumentOutOfRangeException(nameof(source));

        Id = Guid.NewGuid();
        UserId = userId;
        SpotId = spotId;
        Status = status;
        Source = source;
        ClientEventId = clientEventId;
        DeviceCreatedAt = deviceCreatedAt;
        ServerReceivedAt = serverReceivedAt;
    }

    /// <summary>
    /// Сохраняет первый результат синхронизации, время его записи и код причины; повторный вызов ничего не меняет,
    /// поэтому повтор отметки получает первый результат.
    /// </summary>
    public void RecordFirstResult(SyncResult result, DateTimeOffset at, string? reasonCode = null)
    {
        if (SyncResult is not null)
            return;
        if (!Enum.IsDefined(result))
            throw new ArgumentOutOfRangeException(nameof(result));
        if (at < ServerReceivedAt)
            throw new ArgumentOutOfRangeException(nameof(at), "Результат нельзя записать раньше получения события сервером.");

        if (reasonCode is not null && string.IsNullOrWhiteSpace(reasonCode))
            throw new ArgumentException("Код причины не может быть пустым.", nameof(reasonCode));

        SyncResult = result;
        ResultRecordedAt = at;
        ReasonCode = reasonCode;
    }

    /// <summary>Возвращает сохранённый результат синхронизации или <c>null</c>, если его ещё нет.</summary>
    public SyncResult? GetSyncResult() => SyncResult;

    /// <summary>Проверяет, получено ли событие из указанного источника.</summary>
    public bool HasSource(OccupancySource source) => Source == source;
}
