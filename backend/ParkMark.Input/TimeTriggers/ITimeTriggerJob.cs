using ParkMark.Coordination;

namespace ParkMark.Input.TimeTriggers;

/// <summary>
/// Задание «Запуска по времени»: обрабатывает наступившие сроки одного вида. Новое задание — один класс и одна
/// регистрация, цикл при этом не меняется.
/// </summary>
internal interface ITimeTriggerJob
{
    /// <summary>Имя задания в журнале: операция прохода — <c>time-trigger.&lt;имя&gt;</c>.</summary>
    string Name { get; }

    /// <summary>Выполняет задание; <paramref name="services"/> — область DI этого запуска.</summary>
    Task<DueRunReport> RunAsync(IServiceProvider services, CancellationToken ct);
}
