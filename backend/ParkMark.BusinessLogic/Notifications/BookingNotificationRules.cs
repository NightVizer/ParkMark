using System.Globalization;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Notifications;

/// <summary>
/// Сообщения владельцу брони: напоминание о сроке, предложение продления со сроком ответа в местном времени парковки
/// и окончание брони — истечение, отмена администратором и отмена с причиной «Мест нет» с альтернативным адресом.
/// </summary>
internal sealed class BookingNotificationRules
{
    private const string NoSpotsReason = "Мест нет";

    /// <summary>Сопоставляет применённый исход брони с сообщением владельцу.</summary>
    public IReadOnlyList<NotificationDecision> Build(
        Booking booking, BookingDecision change, Models.Entity.Parking parking, string eventKey)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(parking);
        if (change.BookingId is { } bookingId && bookingId != booking.Id)
            throw new ArgumentException("Решение относится к другой брони.", nameof(change));
        if (booking.ParkingId != parking.Id)
            throw new ArgumentException("Бронь относится к другой парковке.", nameof(parking));

        return change.Outcome switch
        {
            BookingRuleOutcome.Remind => [Reminder(Owner(booking), change, parking, eventKey)],
            BookingRuleOutcome.OfferExtension => [ExtensionOffered(Owner(booking), change, parking, eventKey)],
            BookingRuleOutcome.Cancel when change.EndReason == BookingEndReason.NoSpots =>
                [CancelledForNoSpots(Owner(booking), parking, eventKey)],
            BookingRuleOutcome.Cancel when change.EndReason == BookingEndReason.AdminRequested && booking.UserId is { } ownerId =>
                [NotificationDecision.Create(eventKey, ownerId, NotificationType.BookingEnded,
                    "Бронь отменена", "Администратор отменил вашу бронь.")],
            BookingRuleOutcome.Expire => [Expired(Owner(booking), eventKey)],
            _ => []
        };
    }

    private static NotificationDecision Reminder(
        Guid ownerId, BookingDecision change, Models.Entity.Parking parking, string eventKey)
    {
        var dueAt = change.NextCheckAt
            ?? throw new ArgumentException("У напоминания нет срока брони.", nameof(change));

        return NotificationDecision.Create(
            eventKey,
            ownerId,
            NotificationType.BookingReminder,
            $"Бронь ждёт вас до {LocalTime(dueAt, parking)}",
            change.ExtensionOfferFollows
                ? "Если не успеваете, в это время можно будет один раз продлить бронь на час."
                : "Потом бронь истечёт.");
    }

    private static NotificationDecision ExtensionOffered(
        Guid ownerId, BookingDecision change, Models.Entity.Parking parking, string eventKey)
    {
        var replyBy = change.NextCheckAt
            ?? throw new ArgumentException("У предложения продления нет срока ответа.", nameof(change));
        var localReplyBy = LocalTime(replyBy, parking);

        return NotificationDecision.Create(
            eventKey,
            ownerId,
            NotificationType.BookingExtensionOffered,
            "Продлить бронь?",
            $"Вы ещё не приехали. Ответьте до {localReplyBy}, продлеваете ли бронь, иначе она истечёт.");
    }

    private static NotificationDecision CancelledForNoSpots(Guid ownerId, Models.Entity.Parking parking, string eventKey) =>
        NotificationDecision.Create(
            eventKey,
            ownerId,
            NotificationType.BookingEnded,
            "Бронь отменена",
            $"Мест нет, поэтому бронь отменена. Можно поставить машину по адресу: {parking.AlternativeAddress}.",
            reason: NoSpotsReason);

    private static NotificationDecision Expired(Guid ownerId, string eventKey) =>
        NotificationDecision.Create(
            eventKey,
            ownerId,
            NotificationType.BookingEnded,
            "Бронь истекла",
            "Срок брони истёк, место за вами больше не закреплено.");

    /// <summary>Момент в местном времени парковки, «ЧЧ:ММ».</summary>
    private static string LocalTime(DateTimeOffset at, Models.Entity.Parking parking)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(parking.TimeZoneId);
        return TimeZoneInfo.ConvertTime(at, zone).ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    private static Guid Owner(Booking booking) =>
        booking.UserId ?? throw new ArgumentException("У брони нет владельца.", nameof(booking));
}
