namespace ParkMark.Models.Entity;

public class ScheduledTrigger
{
    private Guid? _bookingId;
    private Guid? _parkingSpotId;
    private Guid? _parkingId;
    private Guid? _notificationId;

    public Guid Id { get; }

    public SchedulerJobType JobType { get; private set; }

    public DateTimeOffset RunAt { get; private set; }

    public SchedulerStatus Status { get; private set; }

    /// <summary>Сколько раз выполнение задания подряд завершилось ошибкой.</summary>
    public int FailedAttempts { get; private set; }

    /// <summary>
    /// После ошибки задание не выполняется раньше этого момента (UTC); <see langword="null"/>, если ошибок не было.
    /// Срок задания <see cref="RunAt"/> при этом не меняется: от него зависит смысл задания.
    /// </summary>
    public DateTimeOffset? RetryAfter { get; private set; }

    /// <summary>До какого момента первая попытка или повтор push закреплены за одним исполнителем.</summary>
    public DateTimeOffset? DeliveryLeaseUntil { get; private set; }

    /// <summary>Наибольшая задержка повтора после ошибки.</summary>
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromHours(1);

    public Guid TargetId => (JobType switch
    {
        SchedulerJobType.BookingDeadline => _bookingId,
        SchedulerJobType.SpotCheck => _parkingSpotId,
        SchedulerJobType.ParkingMidnight => _parkingId,
        SchedulerJobType.NotificationRetry => _notificationId,
        SchedulerJobType.BookingReminder => _bookingId,
        _ => null
    }) ?? throw new InvalidOperationException("Для задания не задана цель.");

    private ScheduledTrigger() { }

    /// <summary>Создаёт ожидающее задание для указанной цели и сохраняет срок запуска в UTC.</summary>
    private ScheduledTrigger(SchedulerJobType jobType, Guid targetId, DateTimeOffset runAt)
    {
        if (targetId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор цели задания.", nameof(targetId));

        Id = Guid.NewGuid();
        JobType = jobType;
        switch (jobType)
        {
            case SchedulerJobType.BookingDeadline:
            case SchedulerJobType.BookingReminder:
                _bookingId = targetId;
                break;
            case SchedulerJobType.SpotCheck:
                _parkingSpotId = targetId;
                break;
            case SchedulerJobType.ParkingMidnight:
                _parkingId = targetId;
                break;
            case SchedulerJobType.NotificationRetry:
                _notificationId = targetId;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(jobType));
        }

        RunAt = runAt.ToUniversalTime();
        Status = SchedulerStatus.Pending;
    }

    /// <summary>Проверяет, наступил ли срок запуска ожидающего задания.</summary>
    public bool IsDue(DateTimeOffset now) =>
        Status == SchedulerStatus.Pending && RunAt <= now
        && (RetryAfter is null || RetryAfter <= now)
        && (DeliveryLeaseUntil is null || DeliveryLeaseUntil <= now);

    /// <summary>Резервирует наступившее задание push до <paramref name="until"/> под блокировкой сценария.</summary>
    public void ReserveNotificationDelivery(DateTimeOffset now, DateTimeOffset until)
    {
        if (JobType != SchedulerJobType.NotificationRetry || !IsDue(now) || until <= now)
            throw new InvalidOperationException("Резервировать можно только наступившее задание доставки push.");

        DeliveryLeaseUntil = until.ToUniversalTime();
    }

    /// <summary>
    /// Записывает ошибку выполнения ожидающего задания: следующая попытка — не раньше чем через минуту после первой
    /// ошибки, и задержка удваивается с каждой следующей, но не превышает <see cref="MaxRetryDelay"/>.
    /// </summary>
    public void RecordFailure(DateTimeOffset at)
    {
        if (Status != SchedulerStatus.Pending)
            return;

        FailedAttempts++;
        var minutes = Math.Pow(2, Math.Min(FailedAttempts - 1, 10));
        var delay = TimeSpan.FromMinutes(Math.Min(minutes, MaxRetryDelay.TotalMinutes));
        RetryAfter = (at + delay).ToUniversalTime();
    }

    /// <summary>Возвращает тип задания и идентификатор его цели.</summary>
    public (SchedulerJobType JobType, Guid Id) GetTarget() => (JobType, TargetId);

    /// <summary>Создаёт задание для обработки срока брони.</summary>
    public static ScheduledTrigger ForBookingDeadline(Guid bookingId, DateTimeOffset runAt) =>
        new(SchedulerJobType.BookingDeadline, bookingId, runAt);

    /// <summary>Создаёт задание напоминания владельцу брони о сроке.</summary>
    public static ScheduledTrigger ForBookingReminder(Guid bookingId, DateTimeOffset runAt) =>
        new(SchedulerJobType.BookingReminder, bookingId, runAt);

    /// <summary>Создаёт задание для проверки парковочного места.</summary>
    public static ScheduledTrigger ForSpotCheck(Guid spotId, DateTimeOffset runAt) =>
        new(SchedulerJobType.SpotCheck, spotId, runAt);

    /// <summary>Создаёт задание для обработки полуночи на указанной парковке.</summary>
    public static ScheduledTrigger ForParkingMidnight(Guid parkingId, DateTimeOffset runAt) =>
        new(SchedulerJobType.ParkingMidnight, parkingId, runAt);

    /// <summary>Создаёт задание для повторной отправки уведомления.</summary>
    public static ScheduledTrigger ForNotificationRetry(Guid notificationId, DateTimeOffset runAt) =>
        new(SchedulerJobType.NotificationRetry, notificationId, runAt);

    /// <summary>Отмечает ожидающее задание как обработанное.</summary>
    public void MarkHandled()
    {
        if (Status == SchedulerStatus.Pending)
            Status = SchedulerStatus.Handled;
    }

    /// <summary>Отменяет ожидающее задание.</summary>
    public void Cancel()
    {
        if (Status == SchedulerStatus.Pending)
            Status = SchedulerStatus.Cancel;
    }
}
