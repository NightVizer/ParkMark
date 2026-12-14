using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Местный парковочный день и полночь парковки по её часовому поясу.</summary>
internal sealed class ParkingCalendar
{
    /// <summary>Местный день парковки в момент <paramref name="at"/>.</summary>
    public DateOnly LocalDay(Parking parking, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(parking);
        return parking.GetLocalDay(at);
    }

    /// <summary>Полночь, которой заканчивается местный день <paramref name="day"/>: начало следующих суток, в UTC.</summary>
    public DateTimeOffset MidnightUtc(Parking parking, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(parking);

        var zone = TimeZoneInfo.FindSystemTimeZoneById(parking.TimeZoneId);
        var localMidnight = day.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(localMidnight, zone.GetUtcOffset(localMidnight)).ToUniversalTime();
    }

    /// <summary>Ближайшая полночь парковки строго после момента <paramref name="after"/>, в UTC.</summary>
    public DateTimeOffset NextMidnightUtc(Parking parking, DateTimeOffset after) =>
        MidnightUtc(parking, LocalDay(parking, after));
}
