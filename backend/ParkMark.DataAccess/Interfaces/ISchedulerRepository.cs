using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.DataAccess.Interfaces;

public interface ISchedulerRepository
{
    /// <summary>Добавляет задание планировщика для сохранения при фиксации транзакции.</summary>
    Task AddAsync(ScheduledTrigger scheduledTrigger, CancellationToken ct = default);

    /// <summary>Возвращает задание планировщика по идентификатору или <see langword="null"/>, если оно отсутствует.</summary>
    Task<ScheduledTrigger?> GetByIdAsync(Guid triggerId, CancellationToken ct = default);

    /// <summary>Возвращает задания планировщика указанного типа.</summary>
    Task<IReadOnlyList<ScheduledTrigger>> GetByJobTypeAsync(SchedulerJobType jobType, CancellationToken ct = default);

    /// <summary>Возвращает задания планировщика с указанным статусом.</summary>
    Task<IReadOnlyList<ScheduledTrigger>> GetBySchedulerStatusAsync(SchedulerStatus status, CancellationToken ct = default);

    /// <summary>
    /// Возвращает ожидающие задания указанного типа со сроком запуска не позже <paramref name="now"/>, кроме отложенных
    /// после ошибки до более позднего момента. Порядок — по моменту, с которого задание можно выполнять (срок или конец
    /// отсрочки после ошибки): задания после ошибок не вытесняют наступившие раньше. Не больше <paramref name="limit"/>,
    /// если он задан.
    /// </summary>
    Task<IReadOnlyList<ScheduledTrigger>> GetDueAsync(
        SchedulerJobType jobType, DateTimeOffset now, int? limit = null, CancellationToken ct = default);

    /// <summary>
    /// Заменяет задание срока брони новым в текущей транзакции. Прежнее задание модель уже закрыла (Handled или
    /// Cancel); оно сохраняется сразу, раньше вставки нового, потому что у брони может быть только одно ожидающее
    /// задание срока (частичный UNIQUE). Новое задание сохраняется при фиксации.
    /// </summary>
    Task ReplaceBookingDeadlineAsync(ScheduledTrigger previous, ScheduledTrigger next, CancellationToken ct = default);

    /// <summary>
    /// Находит ожидающее задание проверки срока указанной брони или возвращает <see langword="null"/>, если его нет.
    /// Видит и изменения текущей транзакции, ещё не сохранённые: новое задание после
    /// <see cref="ReplaceBookingDeadlineAsync"/> или <see cref="AddAsync"/> находится, а задание, которое модель уже
    /// закрыла, — нет.
    /// </summary>
    Task<ScheduledTrigger?> GetPendingBookingDeadlineAsync(Guid bookingId, CancellationToken ct = default);

    /// <summary>
    /// Находит ожидающее задание напоминания о брони или возвращает <see langword="null"/>, если его нет. Как
    /// <see cref="GetPendingBookingDeadlineAsync"/>, видит и задание, добавленное в текущей транзакции.
    /// </summary>
    Task<ScheduledTrigger?> GetPendingBookingReminderAsync(Guid bookingId, CancellationToken ct = default);
}
