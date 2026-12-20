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
/// <see cref="ICapacityRules"/>. Свободное место со скрытым закреплением все видят забронированным (ADR 0003); кто
/// занимает место и чья бронь его держит, видит только администратор.
/// </summary>
internal sealed class SpotViews(IUserRepository users, ISchedulerRepository scheduler, ICapacityRules capacity)
{
    private static readonly IReadOnlyDictionary<SpotTag, string> TagNames = new Dictionary<SpotTag, string>
    {
        [SpotTag.Invalid] = "Место для людей с инвалидностью",
        [SpotTag.ElectricVehicleCharging] = "Зарядное место"
    };

    /// <summary>
    /// Место глазами <paramref name="viewer"/>; <paramref name="adminDetails"/> — сведения, прочитанные только для
    /// администратора, иначе <see langword="null"/>.
    /// </summary>
    public SpotView ToView(
        ParkingSnapshot snapshot,
        ParkingSpot spot,
        User viewer,
        AdminSpotDetails? adminDetails)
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
            occupantId is { } id && adminDetails is not null && adminDetails.Occupants.TryGetValue(id, out var occupant)
                ? new OccupantView(occupant.Id, occupant.EmployeeId, UserNames.FullName(occupant), spot.OccupiedAt!.Value)
                : null,
            HeldBookingOf(snapshot, spot) is not null,
            adminDetails is not null && adminDetails.HeldBookings.TryGetValue(spot.Id, out var held) ? held : null);
    }

    /// <summary>
    /// Сведения для администратора о местах <paramref name="spots"/>: кто их занимает и чьи брони держат свободные
    /// места, со сроком текущей стадии брони.
    /// </summary>
    public async Task<AdminSpotDetails> ReadAdminDetailsAsync(
        ParkingSnapshot snapshot,
        IEnumerable<ParkingSpot> spots,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(spots);

        var list = spots.ToArray();
        var occupants = new Dictionary<Guid, User>();
        foreach (var occupantId in list.Select(ParkingSnapshot.OccupantOf).OfType<Guid>().Distinct())
        {
            if (await users.GetByIdAsync(occupantId, ct) is { } occupant)
                occupants[occupantId] = occupant;
        }

        var heldBookings = new Dictionary<Guid, HeldBookingView>();
        foreach (var spot in list)
        {
            if (HeldBookingOf(snapshot, spot) is not { UserId: { } ownerId } booking
                || await users.GetByIdAsync(ownerId, ct) is not { } owner)
                continue;

            var deadline = await scheduler.GetPendingBookingDeadlineAsync(booking.Id, ct);
            heldBookings[spot.Id] = new HeldBookingView(
                booking.Id, owner.Id, owner.EmployeeId, UserNames.FullName(owner), booking.CreatedAt, deadline?.RunAt);
        }

        return new AdminSpotDetails(occupants, heldBookings);
    }

    /// <summary>
    /// Ожидающая бронь, которая держит свободное место, или <see langword="null"/>. На занятом, закрытом или общем месте
    /// закрепления не бывает: «Занял», назначение и закрытие его вытесняют.
    /// </summary>
    private static Booking? HeldBookingOf(ParkingSnapshot snapshot, ParkingSpot spot) =>
        spot.Status == SpotStatus.Free && spot.IsActive && snapshot.Facts(spot).HeldBookingId is { } bookingId
            ? snapshot.FindBooking(bookingId)
            : null;
}

/// <summary>Сведения о местах, которые видит только администратор.</summary>
/// <param name="Occupants">Занимающие места по ID пользователя.</param>
/// <param name="HeldBookings">Брони, держащие свободные места, по ID места.</param>
internal sealed record AdminSpotDetails(
    IReadOnlyDictionary<Guid, User> Occupants,
    IReadOnlyDictionary<Guid, HeldBookingView> HeldBookings);
