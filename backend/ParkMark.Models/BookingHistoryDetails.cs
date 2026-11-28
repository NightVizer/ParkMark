namespace ParkMark.Models;

public class BookingHistoryDetails
{
    private Guid HistoryId { get; set; }

    private HistoryDetailKind DetailKind { get; set; }

    private Guid? BookingId { get; set; }

    private BookingStatus? PreviousStatus { get; set; }

    private BookingStatus? NewStatus { get; set; }

    private string? RefusalReasonCode { get; set; }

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
