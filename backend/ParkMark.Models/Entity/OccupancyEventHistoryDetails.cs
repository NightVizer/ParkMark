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

    /// <summary>Запись истории об исправлении места, на которую ссылается решение администратора по конфликту.</summary>
    public Guid? CorrectionHistoryId { get; private set; }

    /// <summary>Причина решения администратора по конфликту; у автоматического разрешения нет.</summary>
    public string? ResolutionReason { get; private set; }

    /// <summary>
    /// Создаёт детали истории события занятия со статусами места и возможной ссылкой на исходный конфликт. Причина
    /// решения и ссылка на исправление места бывают только у разрешения конфликта.
    /// </summary>
    public OccupancyEventHistoryDetails(
        Guid historyId,
        Guid spotId,
        SpotStatus previousSpotStatus,
        SpotStatus newSpotStatus,
        Guid? occupancyEventId = null,
        Guid? resolvesHistoryId = null,
        Guid? correctionHistoryId = null,
        string? resolutionReason = null)
    {
        if (historyId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор записи истории.", nameof(historyId));
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
        if (occupancyEventId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор события занятия.", nameof(occupancyEventId));
        if (resolvesHistoryId == Guid.Empty || resolvesHistoryId == historyId)
            throw new ArgumentException("Нужен идентификатор исходной записи о конфликте.", nameof(resolvesHistoryId));
        if (correctionHistoryId == Guid.Empty || correctionHistoryId == historyId)
            throw new ArgumentException("Нужен идентификатор записи об исправлении места.", nameof(correctionHistoryId));
        if (resolutionReason is not null && string.IsNullOrWhiteSpace(resolutionReason))
            throw new ArgumentException("Причина решения не может быть пустой.", nameof(resolutionReason));
        if (resolvesHistoryId is null && (correctionHistoryId is not null || resolutionReason is not null))
            throw new ArgumentException("Причина решения и исправление бывают только у разрешения конфликта.");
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
        CorrectionHistoryId = correctionHistoryId;
        ResolutionReason = resolutionReason;
    }

    /// <summary>Проверяет, относятся ли детали к записи истории с указанным идентификатором.</summary>
    internal bool BelongsTo(Guid historyId) => HistoryId == historyId;

    /// <summary>Проверяет, указана ли ссылка на запись истории разрешаемого конфликта.</summary>
    public bool ResolvesConflict() => ResolvesHistoryId.HasValue;
}
