using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Bookings;

/// <summary>Действующая бронь, ожидающая прибытия, вместе с её владельцем на том же снимке.</summary>
public sealed class WaitingBooking
{
    /// <summary>Создаёт факты об ожидающей брони; владелец должен совпадать с <see cref="Booking.UserId"/>.</summary>
    /// <param name="booking">Бронь в статусе Active или ExtensionOffered; правила её только читают.</param>
    /// <param name="owner">Владелец брони с актуальными метками; правила его только читают.</param>
    public WaitingBooking(Booking booking, User owner)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(owner);
        if (booking.UserId != owner.Id)
            throw new ArgumentException("Владелец должен совпадать с пользователем брони.", nameof(owner));
        if (!booking.IsPendingArrival)
            throw new ArgumentException("Ожидающей может быть только бронь до прибытия.", nameof(booking));

        Booking = booking;
        Owner = owner;
    }

    /// <summary>Ожидающая бронь; правила её только читают.</summary>
    public Booking Booking { get; }

    /// <summary>Владелец брони с актуальными метками.</summary>
    public User Owner { get; }
}
