using ParkMark.Models;

namespace ParkMark.DataAccess.Lookups;

internal sealed class SpotStatusLookup(SpotStatus id, string name)
{
    public SpotStatus Id { get; } = id;

    public string Name { get; } = name;
}
