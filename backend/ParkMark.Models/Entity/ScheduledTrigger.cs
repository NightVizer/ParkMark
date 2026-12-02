namespace ParkMark.Models.Entity;

public class ScheduledTrigger
{
    public Guid Id { get; }

    public SchedulerJobType JobType { get; private set; }

    public DateTimeOffset RunAt { get; private set; }

    public SchedulerStatus Status { get; private set; }

    public Guid TargetId { get; private set; }

    /// <summary>Создаёт ожидающее задание для указанной цели и сохраняет срок запуска в UTC.</summary>
    private ScheduledTrigger(SchedulerJobType jobType, Guid targetId, DateTimeOffset runAt)
    {
        if (targetId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор цели задания.", nameof(targetId));

        Id = Guid.NewGuid();
        JobType = jobType;
        TargetId = targetId;
        RunAt = runAt.ToUniversalTime();
        Status = SchedulerStatus.Pending;
    }

    /// <summary>Проверяет, наступил ли срок запуска ожидающего задания.</summary>
    public bool IsDue(DateTimeOffset now) => Status == SchedulerStatus.Pending && RunAt <= now;

    /// <summary>Возвращает тип задания и идентификатор его цели.</summary>
    public (SchedulerJobType JobType, Guid Id) GetTarget() => (JobType, TargetId);

    /// <summary>Создаёт задание для обработки срока брони.</summary>
    public static ScheduledTrigger ForBookingDeadline(Guid bookingId, DateTimeOffset runAt) =>
        new(SchedulerJobType.BookingDeadline, bookingId, runAt);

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
