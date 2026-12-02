namespace ParkMark.Models.Entity;

public class OccupancyEventHistoryDetails
{
    public Guid HistoryId { get; private set; }

    public HistoryDetailKind DetailKind { get; private set; }

    public Guid? OccupancyEventId { get; private set; }

    public Guid SpotId { get; private set; }

    public SpotStatus PreviousSpotStatus { get; private set; }

    public SpotStatus NewSpotStatus { get; private set; }

    public Guid? ResolvesHistoryId { get; private set; }

    /// <summary>Создаёт детали истории события занятия со статусами места и возможной ссылкой на исходный конфликт.</summary>
    public OccupancyEventHistoryDetails(
        Guid historyId,
        Guid spotId,
        SpotStatus previousSpotStatus,
        SpotStatus newSpotStatus,
        Guid? occupancyEventId = null,
        Guid? resolvesHistoryId = null)
    {
        if (historyId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор записи истории.", nameof(historyId));
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
        if (occupancyEventId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор события занятия.", nameof(occupancyEventId));
        if (resolvesHistoryId == Guid.Empty || resolvesHistoryId == historyId)
            throw new ArgumentException("Нужен идентификатор исходной записи о конфликте.", nameof(resolvesHistoryId));
        if (!Enum.IsDefined(previousSpotStatus))
            throw new ArgumentOutOfRangeException(nameof(previousSpotStatus));
        if (!Enum.IsDefined(newSpotStatus))
            throw new ArgumentOutOfRangeException(nameof(newSpotStatus));

        HistoryId = historyId;
        DetailKind = HistoryDetailKind.OccupancyEvent;
        SpotId = spotId;
        PreviousSpotStatus = previousSpotStatus;
        NewSpotStatus = newSpotStatus;
        OccupancyEventId = occupancyEventId;
        ResolvesHistoryId = resolvesHistoryId;
    }

    /// <summary>Проверяет, относятся ли детали к записи истории с указанным идентификатором.</summary>
    internal bool BelongsTo(Guid historyId) => HistoryId == historyId;

    /// <summary>Проверяет, указана ли ссылка на запись истории разрешаемого конфликта.</summary>
    public bool ResolvesConflict() => ResolvesHistoryId.HasValue;
}
