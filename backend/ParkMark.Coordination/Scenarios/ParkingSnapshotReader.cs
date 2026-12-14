using Microsoft.Extensions.Options;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Читает снимок парковки MVP, заданной в настройке «Coordination:ParkingId».</summary>
internal sealed class ParkingSnapshotReader(
    IParkingRepository parkings,
    IBookingRepository bookings,
    IUserRepository users,
    ParkingCalendar calendar,
    IOptions<CoordinationOptions> options)
{
    /// <summary>
    /// Читает для пишущего сценария парковку с этажами и местами, её ожидающие и назначенные брони и владельцев
    /// ожидающих броней. В транзакции сценария сущности отслеживаются, и их изменения сохраняются при фиксации.
    /// </summary>
    public Task<ParkingSnapshot> ReadForChangeAsync(CancellationToken ct) => ReadCoreAsync(ct);

    /// <summary>
    /// Читает снимок только для показа, без транзакции и блокировки, например для карты. Снимок может не совпасть
    /// с тем, что увидит следующий пишущий сценарий.
    /// </summary>
    public Task<ParkingSnapshot> ReadAsync(CancellationToken ct) => ReadCoreAsync(ct);

    private async Task<ParkingSnapshot> ReadCoreAsync(CancellationToken ct)
    {
        var parkingId = options.Value.ParkingId;
        var parking = await parkings.GetByIdAsync(parkingId, ct)
            ?? throw new InvalidOperationException(
                $"Парковки MVP {parkingId} нет в БД: проверьте настройку Coordination:ParkingId.");
        var waiting = await bookings.GetWaitingByParkingIdAsync(parkingId, ct);
        var assigned = await bookings.GetAssignedByParkingIdAsync(parkingId, ct);

        var owners = new Dictionary<Guid, User>();
        foreach (var ownerId in waiting.Select(booking => booking.UserId).OfType<Guid>().Distinct())
        {
            if (await users.GetByIdAsync(ownerId, ct) is { } owner)
                owners[ownerId] = owner;
        }

        return new ParkingSnapshot(parking, [.. waiting, .. assigned], owners, calendar);
    }
}
