using Microsoft.EntityFrameworkCore;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Repositories;

public class BookingRepository : IBookingRepository
{
    private readonly ParkMarkDbContext _parkMarkDbContext;

    public BookingRepository(ParkMarkDbContext parkMarkDbContext)
        => _parkMarkDbContext = parkMarkDbContext;

    public async Task<Booking?> GetByIdAsync(Guid bookingId, CancellationToken cancellationToken = default)
    {
        var booking = await _parkMarkDbContext.Bookings.FirstOrDefaultAsync(x => x.Id == bookingId, cancellationToken);
        if (booking is null)
            return null;

        return booking;
    }

    /// <inheritdoc />
    public async Task<Booking?> GetCurrentByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var booking = await _parkMarkDbContext.Bookings.FirstOrDefaultAsync(x => x.UserId ==  userId && (x.Status == BookingStatus.Active || x.Status == BookingStatus.ExtensionOffered), cancellationToken);
        if (booking is null)
            return null;
        return booking;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Booking>> GetWaitingByParkingIdAsync(
        Guid parkingId, CancellationToken cancellationToken = default)
    {
        return await _parkMarkDbContext.Bookings
            .Where(x => x.ParkingId == parkingId
                && (x.Status == BookingStatus.Active || x.Status == BookingStatus.ExtensionOffered))
            .OrderBy(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Booking>> GetAssignedByParkingIdAsync(
        Guid parkingId, CancellationToken cancellationToken = default)
    {
        return await _parkMarkDbContext.Bookings
            .Where(x => x.ParkingId == parkingId && x.Status == BookingStatus.Assigned)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Booking booking, CancellationToken cancellationToken = default)
    {
        await _parkMarkDbContext.Bookings.AddAsync(booking, cancellationToken);
    }
}
