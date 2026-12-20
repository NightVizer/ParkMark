using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Bookings;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.ParkingActions;

/// <summary>
/// Карта парковки: читает снимок без транзакции и блокировки. Подходит ли место пользователю и его N решает
/// <see cref="ICapacityRules"/>; свободное место со скрытым закреплением показано забронированным (ADR 0003).
/// </summary>
internal sealed class ParkingMapCoordinator(
    ParkingSnapshotReader snapshots,
    IUserRepository users,
    AccessGuard guard,
    ICapacityRules capacity,
    SpotViews spotViews,
    BookingViews bookingViews,
    TimeProvider time) : IParkingMapCoordinator
{
    /// <inheritdoc />
    public async Task<ScenarioResult<ParkingMapView>> GetMapAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            return ScenarioResult<ParkingMapView>.Fail(CoordinationErrorCodes.Unauthenticated);

        var now = time.GetUtcNow();
        var snapshot = await snapshots.ReadAsync(ct);
        var adminDetails = guard.IsAdmin(user)
            ? await spotViews.ReadAdminDetailsAsync(snapshot, snapshot.Spots, ct)
            : null;

        var floors = snapshot.Parking.Floors
            .OrderBy(floor => floor.Number, StringComparer.Ordinal)
            .Select(floor => new FloorView(
                floor.Id,
                floor.Number,
                floor.Spots
                    .OrderBy(spot => spot.Number, StringComparer.Ordinal)
                    .Select(spot => spotViews.ToView(snapshot, spot, user, adminDetails))
                    .ToArray()))
            .ToArray();
        var mine = snapshot.OccupiedBy(user.Id);
        var myBooking = snapshot.Bookings.FirstOrDefault(booking => booking.UserId == user.Id && booking.IsPendingArrival);

        return ScenarioResult<ParkingMapView>.Ok(new ParkingMapView(
            snapshot.Parking.Id,
            snapshot.Parking.Name,
            now,
            capacity.CountCapacity(user, snapshot.AllFacts()),
            floors,
            new MyStateView(
                mine is null ? null : snapshot.RefOf(mine),
                myBooking is null ? null : await bookingViews.ReadAsync(myBooking, snapshot.Parking, ct))));
    }
}
