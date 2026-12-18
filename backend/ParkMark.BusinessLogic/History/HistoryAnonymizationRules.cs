using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.History;

/// <summary>
/// Реализует <see cref="IHistoryRetentionRules"/>. После срока хранения строит копию записи без личности:
/// убирает инициатора, затронутого пользователя, ссылки на бронь и на событие «Занял» или «Освободить» (по ним личность восстанавливается)
/// и текст причины. Сохраняет ID записи, парковку, действие, исход, время, место, статусы до и после, код отказа
/// и ссылку на запись о конфликте.
/// </summary>
internal sealed class HistoryAnonymizationRules : IHistoryRetentionRules
{
    /// <summary>Срок хранения записи истории в годах.</summary>
    private const int RetentionYears = 5;

    /// <inheritdoc />
    public DateTimeOffset AnonymizedUpTo(DateTimeOffset now) => now.AddYears(-RetentionYears);

    /// <inheritdoc />
    public AnonymizationDecision Anonymize(HistoryEntry entry, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(entry);

        // Одна граница с поиском: иначе запись 29 февраля была бы обезличена, но находилась бы по ФИО.
        if (entry.CreatedAt > AnonymizedUpTo(now))
            return AnonymizationDecision.NotDue(entry.Id);

        return AnonymizationDecision.Anonymize(new HistoryEntry(
            entry.Id,
            entry.ParkingId,
            entry.ActionType,
            entry.Status,
            entry.CreatedAt,
            initiatorUserId: null,
            bookingDetails: entry.BookingDetails is { } booking
                ? new BookingHistoryDetails(booking.HistoryId, bookingId: null, booking.PreviousStatus,
                    booking.NewStatus, booking.RefusalReasonCode)
                : null,
            occupancyDetails: entry.OccupancyDetails is { } occupancy
                ? new OccupancyEventHistoryDetails(occupancy.HistoryId, occupancy.SpotId, occupancy.PreviousSpotStatus,
                    occupancy.NewSpotStatus, occupancyEventId: null, occupancy.ResolvesHistoryId)
                : null,
            adminDetails: entry.AdminDetails is { } admin
                ? new AdminActionHistoryDetails(admin.HistoryId, admin.SpotId, admin.PreviousSpotStatus,
                    admin.NewSpotStatus, affectedUserId: null, reason: null, admin.ActionKind)
                : null));
    }
}
