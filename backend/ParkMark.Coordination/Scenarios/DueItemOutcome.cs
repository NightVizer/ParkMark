namespace ParkMark.Coordination.Scenarios;

/// <summary>Исход обработки одного задания «Запуска по времени».</summary>
internal enum DueItemOutcome
{
    /// <summary>Задание выполнено и помечено обработанным.</summary>
    Handled,

    /// <summary>Задание к моменту выполнения уже не ожидало или ещё не наступило.</summary>
    Skipped
}
