namespace ParkMark.BusinessLogic.Analytics;

/// <summary>
/// Окно отчёта — полуинтервал [<see cref="From"/>, <see cref="To"/>), границы сравниваются как моменты времени.
/// Конструктор границы не проверяет: пустое или перевёрнутое окно правило отклоняет исходом
/// <see cref="AnalyticsRuleOutcome.InvalidWindow"/>.
/// </summary>
public sealed class AnalyticsWindow(DateTimeOffset from, DateTimeOffset to)
{
    /// <summary>Начало окна, включительно.</summary>
    public DateTimeOffset From { get; } = from;

    /// <summary>Конец окна, не включительно.</summary>
    public DateTimeOffset To { get; } = to;

    /// <summary>Окно непустое: начало раньше конца.</summary>
    internal bool IsValid => From < To;

    /// <summary>Момент входит в окно: не раньше начала и раньше конца.</summary>
    internal bool Contains(DateTimeOffset at) => at >= From && at < To;
}
