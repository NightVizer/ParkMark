namespace ParkMark.Coordination.Bookings;

/// <summary>
/// Бронь до прибытия: создание, текущая бронь, продление, отмена и обработка наступивших сроков. Команда по брони
/// сначала применяет переход по сроку: если бронь к этому моменту истекла, истечение сохраняется; продление, «Я приехал»
/// и отмена в открытом окне ответа сохраняют и наступившее предложение (без уведомления). Создание брони и «Я приехал»
/// сначала применяют наступившие сроки чужих броней и отдают освободившиеся места очереди; перераспределение после
/// команды делает то же. Чужая или неизвестная бронь — <see cref="CoordinationErrorCodes.BookingNotFound"/>.
/// </summary>
public interface IBookingCoordinator
{
    /// <summary>
    /// Создаёт бронь со скрытым закреплением свободного подходящего места или в виртуальной очереди. Отказы:
    /// <see cref="CoordinationErrorCodes.NoSpots"/> с запасной парковкой (вместимость N = 0 или превышен лимит),
    /// <see cref="CoordinationErrorCodes.BookingAlreadyActive"/>, <see cref="CoordinationErrorCodes.AlreadyOccupying"/>.
    /// Каждый отказ сохраняется в истории как отказ без брони.
    /// </summary>
    Task<ScenarioResult<BookingView>> CreateAsync(Guid userId, CancellationToken ct);

    /// <summary>Текущая бронь пользователя, ожидающая прибытия, со сроком стадии или <see langword="null"/>.</summary>
    Task<BookingView?> GetCurrentAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Продлевает бронь в окне ответа на час от ответа, не дальше полуночи парковки, один раз. Отказы:
    /// <see cref="CoordinationErrorCodes.ExtensionNotOffered"/>, <see cref="CoordinationErrorCodes.ExtensionAlreadyUsed"/>,
    /// <see cref="CoordinationErrorCodes.BookingNotActive"/> (бронь окончена или истекла к моменту ответа — истечение
    /// сохраняется).
    /// </summary>
    Task<ScenarioResult<BookingView>> ExtendAsync(Guid userId, Guid bookingId, CancellationToken ct);

    /// <summary>
    /// «Я приехал»: назначает брони место и занимает его; номер места и этаж видны только в ответе. Повтор по уже
    /// назначенной или завершённой брони возвращает сохранённое назначение (статус места — текущий) без записи
    /// и уведомления. Отказы: <see cref="CoordinationErrorCodes.NoSpots"/> с запасной парковкой (места нет — бронь
    /// отменяется «Мест нет» с уведомлением, отмена сохраняется), <see cref="CoordinationErrorCodes.BookingNotActive"/>
    /// (бронь отменена, истекла или истекла к этому моменту — тогда истечение сохраняется).
    /// </summary>
    Task<ScenarioResult<ArrivalView>> ArriveAsync(Guid userId, Guid bookingId, CancellationToken ct);

    /// <summary>
    /// Отменяет бронь без уведомления. Повтор и бронь, истёкшая к моменту отмены, — успех. Если у брони было скрытое
    /// закрепление, место получает первая подходящая бронь виртуальной очереди.
    /// </summary>
    Task<ScenarioResult> CancelAsync(Guid userId, Guid bookingId, CancellationToken ct);

    /// <summary>Отменяет ожидающую бронь парковки от имени администратора и уведомляет владельца.</summary>
    Task<ScenarioResult> CancelByAdminAsync(Guid adminId, Guid bookingId, CancellationToken ct);

    /// <summary>
    /// «Запуск по времени»: обрабатывает наступившие сроки броней, затем наступившие напоминания о бронях — пачками,
    /// каждое задание в своей транзакции; итог прохода — сумма. Напоминание получает только ждущая бронь, пока её срок
    /// не наступил, одно на срок. Ошибка задания журналируется (<c>booking.deadline-failed</c> или
    /// <c>booking.reminder-failed</c>), задание остаётся ожидающим и выполнится при следующем запуске.
    /// </summary>
    Task<DueRunReport> ProcessDueDeadlinesAsync(CancellationToken ct);
}
