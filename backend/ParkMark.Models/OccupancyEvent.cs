namespace ParkMark.Models;

public class OccupancyEvent
{
    private Guid Id { get; }

    private Guid? UserId { get; set; }

    private Guid SpotId { get; set; }

    private OccupancyStatus Status { get; set; }

    private OccupancySource Source { get; set; }

    private SyncResult? SyncResult { get; set; }

    private Guid ClientEventId { get; set; }

    private DateTimeOffset DeviceCreatedAt { get; set; }

    private DateTimeOffset ServerReceivedAt { get; set; }

    private DateTimeOffset? ResultRecordedAt { get; set; }

    /// <summary>Создаёт событие занятия или освобождения места со временем на устройстве и сервере.</summary>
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

    /// <summary>Сохраняет первый результат синхронизации и время его записи.</summary>
    public void RecordFirstResult(SyncResult result, DateTimeOffset at)
    {
        if (SyncResult is not null)
            return;
        if (!Enum.IsDefined(result))
            throw new ArgumentOutOfRangeException(nameof(result));
        if (at < ServerReceivedAt)
            throw new ArgumentOutOfRangeException(nameof(at), "Результат нельзя записать раньше получения события сервером.");

        SyncResult = result;
        ResultRecordedAt = at;
    }

    /// <summary>Возвращает сохранённый результат синхронизации или <c>null</c>, если его ещё нет.</summary>
    public SyncResult? GetSyncResult() => SyncResult;

    /// <summary>Проверяет, получено ли событие из указанного источника.</summary>
    public bool HasSource(OccupancySource source) => Source == source;
}
