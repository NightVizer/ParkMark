namespace ParkMark.ExternalChannels.Map;

internal sealed record MapUpdate(Guid ParkingId, IReadOnlyList<Guid> SpotIds);

internal static class MapUpdateEncoder
{
    public static MapUpdate Encode(Guid parkingId, IReadOnlyCollection<Guid> spotIds) =>
        new(parkingId, spotIds.ToArray());
}
