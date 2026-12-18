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

    /// <summary>
    /// Парковка MVP без этажей и мест, для сценариев, которым нужен только её часовой пояс, а место они читают сами:
    /// испорченное место или бронь парковки такое чтение не ломают. Изменения этой парковки не сохраняются.
    /// </summary>
    public async Task<Parking> ReadParkingAsync(CancellationToken ct)
    {
        var parkingId = options.Value.ParkingId;
        return await parkings.GetWithoutSpotsAsync(parkingId, ct) ?? throw MissingParking(parkingId);
    }

    private async Task<ParkingSnapshot> ReadCoreAsync(CancellationToken ct)
    {
        var parkingId = options.Value.ParkingId;
        var parking = await parkings.GetByIdAsync(parkingId, ct) ?? throw MissingParking(parkingId);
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

    private static InvalidOperationException MissingParking(Guid parkingId) =>
        new($"Парковки MVP {parkingId} нет в БД: проверьте настройку Coordination:ParkingId.");
}
