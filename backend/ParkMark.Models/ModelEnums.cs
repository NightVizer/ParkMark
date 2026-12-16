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
    NoSpots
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
    ConflictResolved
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
    NotificationRetry
}

public enum SpotTag
{
    Invalid,
    ElectricVehicleCharging
}

public enum AdminActionKind
{
    Close,
    Reopen,
    Release,
    ReleaseWithoutAsking,
    Assign
}
