using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination;

/// <summary>Ссылка на место: номер, этаж и статус на момент ответа.</summary>
public sealed record SpotRefView(Guid SpotId, string Number, Guid FloorId, string FloorNumber, SpotStatus Status)
{
    /// <summary>
    /// Ссылка на место <paramref name="spotId"/> парковки <paramref name="parking"/> с этажами и местами или
    /// <see langword="null"/>, если такого места на парковке нет.
    /// </summary>
    internal static SpotRefView? Find(Parking parking, Guid spotId)
    {
        ArgumentNullException.ThrowIfNull(parking);

        foreach (var floor in parking.Floors)
        {
            if (floor.Spots.FirstOrDefault(spot => spot.Id == spotId) is { } spot)
                return new SpotRefView(spot.Id, spot.Number, floor.Id, floor.Number, spot.Status);
        }

        return null;
    }
}
