namespace ParkMark.Coordination;

/// <summary>Итог одного вызова «Запуска по времени».</summary>
/// <param name="Handled">Задания, выполненные и помеченные обработанными, в том числе устаревшие.</param>
/// <param name="Skipped">Задания, которые к моменту выполнения уже не ожидали или ещё не наступили.</param>
/// <param name="Failed">Задания с ошибкой: она журналируется, задание остаётся ожидающим и повторится.</param>
public sealed record DueRunReport(int Handled, int Skipped, int Failed);
