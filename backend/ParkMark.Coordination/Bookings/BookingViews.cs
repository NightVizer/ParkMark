using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Bookings;

/// <summary>
/// Собирает <see cref="BookingView"/>: срок стадии — срок ожидающего задания брони, место закрепления — из парковки со
/// всеми местами.
/// </summary>
internal sealed class BookingViews(ISchedulerRepository scheduler)
{
    /// <summary>
    /// Читает срок стадии и собирает представление брони только для показа, без транзакции. У ожидающей брони без
    /// задания срок не показывается.
    /// </summary>
    public async Task<BookingView> ReadAsync(Booking booking, Parking parking, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);

        var deadline = booking.IsPendingArrival
            ? (await scheduler.GetPendingBookingDeadlineAsync(booking.Id, ct))?.RunAt
            : null;
        return ToView(booking, deadline, parking);
    }

    /// <summary>
    /// Представление брони со сроком текущей стадии <paramref name="deadlineAt"/>. <paramref name="parking"/> — с этажами
    /// и местами: из него берётся место закрепления.
    /// </summary>
    public static BookingView ToView(Booking booking, DateTimeOffset? deadlineAt, Parking parking)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(parking);

        var isVirtual = booking.IsPendingArrival && booking.HeldSpotId is null;
        var heldSpot = booking.IsPendingArrival && booking.HeldSpotId is { } heldSpotId
            ? HeldSpotOf(parking, heldSpotId, booking.Id)
            : null;
        return new BookingView(
            booking.Id,
            booking.Status,
            booking.CreatedAt,
            booking.IsPendingArrival ? deadlineAt : null,
            booking.Status == BookingStatus.ExtensionOffered,
            isVirtual,
            isVirtual ? parking.AlternativeAddress : null,
            heldSpot);
    }

    private static SpotRefView HeldSpotOf(Parking parking, Guid spotId, Guid bookingId)
    {
        foreach (var floor in parking.Floors)
        {
            if (floor.Spots.FirstOrDefault(spot => spot.Id == spotId) is { } spot)
                return new SpotRefView(spot.Id, spot.Number, floor.Id, floor.Number, spot.Status);
        }

        throw new InvalidOperationException($"Места {spotId} закрепления брони {bookingId} нет на парковке {parking.Id}.");
    }
}
