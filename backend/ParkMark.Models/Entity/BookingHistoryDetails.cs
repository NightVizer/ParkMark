namespace ParkMark.Models.Entity;

public class BookingHistoryDetails
{
    public Guid HistoryId { get; private set; }

    public HistoryDetailKind DetailKind { get; private set; }

    public Guid? BookingId { get; private set; }

    public BookingStatus? PreviousStatus { get; private set; }

    public BookingStatus? NewStatus { get; private set; }

    public string? RefusalReasonCode { get; private set; }

    /// <summary>Создаёт детали истории брони с её статусами и возможной причиной отказа.</summary>
    public BookingHistoryDetails(
        Guid historyId,
        Guid? bookingId = null,
        BookingStatus? previousStatus = null,
        BookingStatus? newStatus = null,
        string? refusalReasonCode = null)
    {
        if (historyId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор записи истории.", nameof(historyId));
        if (bookingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор брони.", nameof(bookingId));
        if (previousStatus is { } previous && !Enum.IsDefined(previous))
            throw new ArgumentOutOfRangeException(nameof(previousStatus));
        if (newStatus is { } current && !Enum.IsDefined(current))
            throw new ArgumentOutOfRangeException(nameof(newStatus));

        HistoryId = historyId;
        DetailKind = HistoryDetailKind.Booking;
        BookingId = bookingId;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        RefusalReasonCode = refusalReasonCode;
    }

    /// <summary>Проверяет, относятся ли детали к записи истории с указанным идентификатором.</summary>
    internal bool BelongsTo(Guid historyId) => HistoryId == historyId;

    /// <summary>Проверяет, указаны ли два разных статуса брони.</summary>
    public bool DescribesStatusChange() =>
        PreviousStatus.HasValue && NewStatus.HasValue && PreviousStatus != NewStatus;
}
