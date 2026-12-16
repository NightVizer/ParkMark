namespace ParkMark.Input.TimeTriggers;

/// <summary>Настройки «Запуска по времени» (секция <c>TimeTriggers</c>).</summary>
public sealed class TimeTriggerOptions
{
    /// <summary>Имя секции настроек.</summary>
    public const string SectionName = "TimeTriggers";

    /// <summary>Выключатель цикла. Выключенный цикл не вызывает ни одного задания.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Интервал между проходами цикла; больше нуля, проверяется при старте.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(5);
}
