using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Mappings;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.ParkingActions;

/// <summary>
/// Место глазами пользователя — для карты и ответа на действие администратора. Подходит ли место пользователю, решает
/// <see cref="ICapacityRules"/>; занимающих видит только администратор; скрытое закрепление не видно.
/// </summary>
internal sealed class SpotViews(IUserRepository users, ICapacityRules capacity)
{
    private static readonly IReadOnlyDictionary<SpotTag, string> TagNames = new Dictionary<SpotTag, string>
    {
        [SpotTag.Invalid] = "Место для людей с инвалидностью",
        [SpotTag.ElectricVehicleCharging] = "Зарядное место"
    };

    /// <summary>
    /// Место глазами <paramref name="viewer"/>; <paramref name="occupants"/> — занимающие места, прочитанные только для
    /// администратора, иначе <see langword="null"/>.
    /// </summary>
    public SpotView ToView(
        ParkingSnapshot snapshot,
        ParkingSpot spot,
        User viewer,
        IReadOnlyDictionary<Guid, User>? occupants)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(spot);
        ArgumentNullException.ThrowIfNull(viewer);

        var occupantId = ParkingSnapshot.OccupantOf(spot);
        return new SpotView(
            spot.Id,
            spot.Number,
            spot.Status,
            spot.IsActive,
            spot.SpotTags.Order()
                .Select(tag => new SpotPropertyView(LookupMapping.SpotTagId(tag), tag.ToString(), TagNames[tag]))
                .ToArray(),
            capacity.IsUsableBy(viewer, snapshot.Facts(spot)),
            occupantId == viewer.Id,
            occupantId is { } id && occupants is not null && occupants.TryGetValue(id, out var occupant)
                ? new OccupantView(occupant.Id, occupant.EmployeeId, UserNames.FullName(occupant), spot.OccupiedAt!.Value)
                : null);
    }

    /// <summary>Пользователи, занимающие места <paramref name="spots"/>, — только для администратора.</summary>
    public async Task<IReadOnlyDictionary<Guid, User>> ReadOccupantsAsync(
        IEnumerable<ParkingSpot> spots,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(spots);

        var occupants = new Dictionary<Guid, User>();
        foreach (var occupantId in spots.Select(ParkingSnapshot.OccupantOf).OfType<Guid>().Distinct())
        {
            if (await users.GetByIdAsync(occupantId, ct) is { } occupant)
                occupants[occupantId] = occupant;
        }

        return occupants;
    }
}
