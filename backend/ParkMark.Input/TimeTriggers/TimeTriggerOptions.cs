namespace ParkMark.Input.TimeTriggers;

/// <summary>Настройки «Запуска по времени» (секция <c>TimeTriggers</c>).</summary>
internal sealed class TimeTriggerOptions
{
    /// <summary>Имя секции настроек.</summary>
    public const string SectionName = "TimeTriggers";

    /// <summary>Самый короткий интервал: таймер считает в миллисекундах.</summary>
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMilliseconds(1);

    /// <summary>Самый длинный интервал, который допускает <see cref="PeriodicTimer"/>.</summary>
    public static readonly TimeSpan MaximumInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    /// <summary>Выключатель цикла. Выключенный цикл не вызывает ни одного задания.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Интервал между проходами цикла; от 1 мс до 49 суток, проверяется при старте.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(5);
}
