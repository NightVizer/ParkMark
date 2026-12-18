using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Notifications;

/// <summary>
/// Реализует <see cref="INotificationRules"/>: проверяет ключ события и передаёт вызов классу правил своего повода.
/// </summary>
internal sealed class NotificationRules(
    BookingNotificationRules bookingRules,
    OccupancyNotificationRules occupancyRules,
    ConflictNotificationRules conflictRules) : INotificationRules
{
    /// <inheritdoc />
    public IReadOnlyList<NotificationDecision> ForBooking(
        Booking booking, BookingDecision change, Models.Entity.Parking parking, string eventKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventKey);
        return bookingRules.Build(booking, change, parking, eventKey);
    }

    /// <inheritdoc />
    public IReadOnlyList<NotificationDecision> ForNightCheck(NightOccupancyDecision change, Guid? questionId, string eventKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventKey);
        return occupancyRules.BuildNight(change, questionId, eventKey);
    }

    /// <inheritdoc />
    public IReadOnlyList<NotificationDecision> ForAdminCorrection(
        AdminCorrectionDecision change, Guid? questionId, IReadOnlySet<Guid> adminIds, string eventKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventKey);
        return occupancyRules.BuildAdmin(change, questionId, adminIds, eventKey);
    }

    /// <inheritdoc />
    public IReadOnlyList<NotificationDecision> ForConflict(OfflineActionDecision change, IReadOnlySet<Guid> adminIds, string eventKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventKey);
        return conflictRules.Build(change, adminIds, eventKey);
    }
}
