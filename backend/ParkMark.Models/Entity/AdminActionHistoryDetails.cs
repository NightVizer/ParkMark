namespace ParkMark.Models.Entity;

public class AdminActionHistoryDetails
{
    public Guid HistoryId { get; private set; }

    public HistoryDetailKind DetailKind { get; private set; }

    public Guid SpotId { get; private set; }

    public Guid? AffectedUserId { get; private set; }

    public SpotStatus PreviousSpotStatus { get; private set; }

    public SpotStatus NewSpotStatus { get; private set; }

    public string? Reason { get; private set; }

    /// <summary>Создаёт детали истории административного действия со статусами места до и после него.</summary>
    public AdminActionHistoryDetails(
        Guid historyId,
        Guid spotId,
        SpotStatus previousSpotStatus,
        SpotStatus newSpotStatus,
        Guid? affectedUserId = null,
        string? reason = null)
    {
        if (historyId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор записи истории.", nameof(historyId));
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
        if (affectedUserId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор затронутого пользователя.", nameof(affectedUserId));
        if (!Enum.IsDefined(previousSpotStatus))
            throw new ArgumentOutOfRangeException(nameof(previousSpotStatus));
        if (!Enum.IsDefined(newSpotStatus))
            throw new ArgumentOutOfRangeException(nameof(newSpotStatus));

        HistoryId = historyId;
        DetailKind = HistoryDetailKind.AdminAction;
        SpotId = spotId;
        PreviousSpotStatus = previousSpotStatus;
        NewSpotStatus = newSpotStatus;
        AffectedUserId = affectedUserId;
        Reason = reason;
    }

    /// <summary>Проверяет, относятся ли детали к записи истории с указанным идентификатором.</summary>
    internal bool BelongsTo(Guid historyId) => HistoryId == historyId;

    /// <summary>Проверяет, указана ли непустая причина административного действия.</summary>
    public bool HasCorrectionReason() => !string.IsNullOrWhiteSpace(Reason);
}
