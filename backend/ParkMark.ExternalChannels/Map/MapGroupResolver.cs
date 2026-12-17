namespace ParkMark.ExternalChannels.Map;

internal static class MapGroupResolver
{
    public static string ForParking(Guid parkingId) => $"parking:{parkingId:D}";
}
