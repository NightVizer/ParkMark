namespace ParkMark.Models;

public enum UserRole
{
    Employee,
    Admin
}

public enum BookingStatus
{
    Active,
    ExtensionOffered,
    Assigned,
    Completed,
    Cancelled,
    Expired
}

public enum BookingEndReason
{
    UserRequested,
    NoSpots,
    AdminRequested
}

public enum SpotStatus
{
    Free,
    Occupied,
    Unavailable,
    Mutual,
    Questioned
}

public enum OccupancyStatus
{
    Occupy,
    Release
}

public enum OccupancySource
{
    Online,
    Offline
}

public enum SyncResult
{
    Accepted,
    Rejected,
    Conflict
}

public enum NotificationType
{
    BookingReminder,
    BookingExtensionOffered,
    BookingEnded,
    NightConfirmationRequested,
    MoveRequested,
    SpotReleased,
    ConflictDetected,
    ConflictResolved,

    /// <summary>
    /// Ответ владельца занятия на вопрос администратора «уберёте машину?» — администратору, задавшему вопрос.
    /// </summary>
    MoveAnswered
}

public enum NotificationStatus
{
    Pending,
    Sent,
    Read,
    Undelivered
}

public enum SchedulerStatus
{
    Cancel,
    Pending,
    Handled
}

public enum HistoryActionType
{
    BookingCreated,
    BookingExtensionOffered,
    BookingExtended,
    BookingAssigned,
    BookingCancelled,
    BookingExpired,
    BookingCompleted,
    SpotOccupied,
    SpotReleased,
    NightQuestioned,
    NightConfirmed,
    OfflineConflictDetected,
    OfflineConflictResolved,
    AdminCorrection
}

public enum HistoryStatus
{
    Succeeded,
    Rejected,
    Conflict
}

public enum HistoryDetailKind
{
    Booking,
    OccupancyEvent,
    AdminAction
}

public enum UserTag
{
    Disability,
    ElectricVehicle
}

public enum SchedulerJobType
{
    BookingDeadline,
    SpotCheck,
    ParkingMidnight,
    NotificationRetry,

    /// <summary>Напоминание владельцу ждущей брони за 15 минут до срока; цель — бронь.</summary>
    BookingReminder
}

public enum SpotTag
{
    Invalid,
    ElectricVehicleCharging
}

/// <summary>Вид действия администратора над местом.</summary>
public enum AdminActionKind
{
    /// <summary>Закрыть место.</summary>
    Close,

    /// <summary>Открыть закрытое место.</summary>
    Reopen,

    /// <summary>Освободить занятое место с вопросом владельцу: место не меняется, пока владелец не ответит.</summary>
    Release,

    /// <summary>Освободить занятое место без вопроса владельцу, в том числе в «Освободить все».</summary>
    ReleaseWithoutAsking,

    /// <summary>Назначить место сотруднику или себе.</summary>
    Assign
}
