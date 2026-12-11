namespace ParkMark.BusinessLogic.Analytics;

/// <summary>Исход расчёта аналитики.</summary>
public enum AnalyticsRuleOutcome
{
    /// <summary>Отчёт построен.</summary>
    Ok,

    /// <summary>Окно пустое или перевёрнутое либо шаг интервала не положителен; отчёт не строится.</summary>
    InvalidWindow
}

/// <summary>Загрузка одного этажа на начало одного интервала. Значения неотрицательны.</summary>
public sealed class FloorLoadSample
{
    internal FloorLoadSample(Guid floorId, DateTimeOffset bucketStart, int occupied, int available)
    {
        FloorId = floorId;
        BucketStart = bucketStart;
        Occupied = occupied;
        Available = available;
    }

    /// <summary>Этаж.</summary>
    public Guid FloorId { get; }

    /// <summary>Начало интервала.</summary>
    public DateTimeOffset BucketStart { get; }

    /// <summary>Занятые места, включая места «под вопросом».</summary>
    public int Occupied { get; }

    /// <summary>Доступные места — входящие во вместимость; общие и закрытые места сюда не входят.</summary>
    public int Available { get; }
}

/// <summary>
/// Отчёт о занятости: по одному срезу на пару этаж и начало интервала, упорядочены по этажу, затем по началу интервала.
/// При <see cref="AnalyticsRuleOutcome.InvalidWindow"/> срезов нет.
/// </summary>
public sealed class OccupancyReport
{
    private OccupancyReport(AnalyticsRuleOutcome outcome, IReadOnlyList<FloorLoadSample> load)
    {
        Outcome = outcome;
        Load = load;
    }

    /// <summary>Исход расчёта.</summary>
    public AnalyticsRuleOutcome Outcome { get; }

    /// <summary>Загрузка по этажам и интервалам.</summary>
    public IReadOnlyList<FloorLoadSample> Load { get; }

    internal static OccupancyReport Ok(IReadOnlyList<FloorLoadSample> load) => new(AnalyticsRuleOutcome.Ok, load);

    internal static OccupancyReport InvalidWindow() => new(AnalyticsRuleOutcome.InvalidWindow, []);
}

/// <summary>Отчёт о запросах брони за окно. При <see cref="AnalyticsRuleOutcome.Ok"/> оба счётчика заданы, включая ноль.</summary>
public sealed class RequestReport
{
    private RequestReport(AnalyticsRuleOutcome outcome, int succeeded, int refusedNoSpots)
    {
        Outcome = outcome;
        Succeeded = succeeded;
        RefusedNoSpots = refusedNoSpots;
    }

    /// <summary>Исход расчёта.</summary>
    public AnalyticsRuleOutcome Outcome { get; }

    /// <summary>Принятые запросы на создание брони, включая бронь в виртуальную очередь.</summary>
    public int Succeeded { get; }

    /// <summary>Отказы в создании брони «Мест нет», включая отказы без брони.</summary>
    public int RefusedNoSpots { get; }

    internal static RequestReport Ok(int succeeded, int refusedNoSpots) =>
        new(AnalyticsRuleOutcome.Ok, succeeded, refusedNoSpots);

    internal static RequestReport InvalidWindow() => new(AnalyticsRuleOutcome.InvalidWindow, 0, 0);
}
