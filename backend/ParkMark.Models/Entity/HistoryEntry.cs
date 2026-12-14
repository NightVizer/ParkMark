namespace ParkMark.Models.Entity;

public class HistoryEntry
{
    public Guid Id { get; }

    /// <summary>Парковка, к которой относится запись, в том числе отказ без брони.</summary>
    public Guid ParkingId { get; private set; }

    public HistoryActionType ActionType { get; private set; }

    public HistoryDetailKind DetailKind { get; private set; }

    public Guid? InitiatorUserId { get; private set; }

    public HistoryStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public BookingHistoryDetails? BookingDetails { get; private set; }

    public OccupancyEventHistoryDetails? OccupancyDetails { get; private set; }

    public AdminActionHistoryDetails? AdminDetails { get; private set; }

    /// <summary>Создаёт запись истории с одним блоком деталей, проверяя его идентификатор и соответствие типу действия.</summary>
    private HistoryEntry(Guid id)
    {
        Id = id;
    }
    public HistoryEntry(
        Guid id,
        Guid parkingId,
        HistoryActionType actionType,
        HistoryStatus status,
        DateTimeOffset createdAt,
        Guid? initiatorUserId = null,
        BookingHistoryDetails? bookingDetails = null,
        OccupancyEventHistoryDetails? occupancyDetails = null,
        AdminActionHistoryDetails? adminDetails = null)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор записи истории.", nameof(id));
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужна парковка записи истории.", nameof(parkingId));
        if (initiatorUserId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор инициатора.", nameof(initiatorUserId));
        if (!Enum.IsDefined(actionType))
            throw new ArgumentOutOfRangeException(nameof(actionType));
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));

        var detailKind = (bookingDetails, occupancyDetails, adminDetails) switch
        {
            ({ } booking, null, null) when booking.BelongsTo(id) => HistoryDetailKind.Booking,
            (null, { } occupancy, null) when occupancy.BelongsTo(id) => HistoryDetailKind.OccupancyEvent,
            (null, null, { } admin) when admin.BelongsTo(id) => HistoryDetailKind.AdminAction,
            _ => throw new ArgumentException("Нужна ровно одна сущность деталей с идентификатором этой записи истории.")
        };

        var detailsMatchAction = actionType switch
        {
            HistoryActionType.BookingCreated or HistoryActionType.BookingExtensionOffered or
            HistoryActionType.BookingExtended or HistoryActionType.BookingAssigned or
            HistoryActionType.BookingCancelled or HistoryActionType.BookingExpired or
            HistoryActionType.BookingCompleted => detailKind == HistoryDetailKind.Booking,
            HistoryActionType.NightQuestioned or HistoryActionType.NightConfirmed or
            HistoryActionType.OfflineConflictDetected => detailKind == HistoryDetailKind.OccupancyEvent,
            HistoryActionType.SpotOccupied or HistoryActionType.SpotReleased or
            HistoryActionType.OfflineConflictResolved =>
                detailKind is HistoryDetailKind.OccupancyEvent or HistoryDetailKind.AdminAction,
            HistoryActionType.AdminCorrection => detailKind == HistoryDetailKind.AdminAction,
            _ => false
        };
        if (!detailsMatchAction)
            throw new ArgumentException("Тип деталей не соответствует действию в истории.", nameof(actionType));

        Id = id;
        ParkingId = parkingId;
        ActionType = actionType;
        DetailKind = detailKind;
        Status = status;
        CreatedAt = createdAt;
        InitiatorUserId = initiatorUserId;
        BookingDetails = bookingDetails;
        OccupancyDetails = occupancyDetails;
        AdminDetails = adminDetails;
    }
}
