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
/// <see cref="ICapacityRules"/>; скрытое закрепление на карте не видно.
/// </summary>
internal sealed class ParkingMapCoordinator(
    ParkingSnapshotReader snapshots,
    IUserRepository users,
    AccessGuard guard,
    ICapacityRules capacity,
    BookingViews bookingViews,
    TimeProvider time) : IParkingMapCoordinator
{
    private static readonly IReadOnlyDictionary<SpotTag, string> TagNames = new Dictionary<SpotTag, string>
    {
        [SpotTag.Invalid] = "Место для людей с инвалидностью",
        [SpotTag.ElectricVehicleCharging] = "Зарядное место"
    };

    /// <inheritdoc />
    public async Task<ScenarioResult<ParkingMapView>> GetMapAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            return ScenarioResult<ParkingMapView>.Fail(CoordinationErrorCodes.Unauthenticated);

        var now = time.GetUtcNow();
        var snapshot = await snapshots.ReadAsync(ct);
        var occupants = guard.IsAdmin(user) ? await ReadOccupantsAsync(snapshot, ct) : null;

        var floors = snapshot.Parking.Floors
            .OrderBy(floor => floor.Number, StringComparer.Ordinal)
            .Select(floor => new FloorView(
                floor.Id,
                floor.Number,
                floor.Spots
                    .OrderBy(spot => spot.Number, StringComparer.Ordinal)
                    .Select(spot => ToSpotView(snapshot, spot, user, occupants))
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

    private SpotView ToSpotView(
        ParkingSnapshot snapshot,
        ParkingSpot spot,
        User user,
        IReadOnlyDictionary<Guid, User>? occupants)
    {
        var occupantId = ParkingSnapshot.OccupantOf(spot);
        return new SpotView(
            spot.Id,
            spot.Number,
            spot.Status,
            spot.IsActive,
            spot.SpotTags.Order().Select(tag => new SpotPropertyView(tag.ToString(), TagNames[tag])).ToArray(),
            capacity.IsUsableBy(user, snapshot.Facts(spot)),
            occupantId == user.Id,
            occupantId is { } id && occupants is not null && occupants.TryGetValue(id, out var occupant)
                ? new OccupantView(occupant.Id, occupant.EmployeeId, UserNames.FullName(occupant), spot.OccupiedAt!.Value)
                : null);
    }

    /// <summary>Пользователи, занимающие места, — только для карты администратора.</summary>
    private async Task<IReadOnlyDictionary<Guid, User>> ReadOccupantsAsync(ParkingSnapshot snapshot, CancellationToken ct)
    {
        var occupants = new Dictionary<Guid, User>();
        foreach (var occupantId in snapshot.Spots.Select(ParkingSnapshot.OccupantOf).OfType<Guid>().Distinct())
        {
            if (await users.GetByIdAsync(occupantId, ct) is { } occupant)
                occupants[occupantId] = occupant;
        }

        return occupants;
    }
}
