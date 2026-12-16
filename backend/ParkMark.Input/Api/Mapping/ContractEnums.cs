using ParkMark.Input.Api.Contracts;
using ParkMark.Models;

namespace ParkMark.Input.Api.Mapping;

/// <summary>
/// Перевод перечислений модели в перечисления контракта и обратно — единственное место всех пар. Перечисления
/// контракта объявлены отдельно, чтобы новое или переименованное значение модели не попало в API незаметно.
/// Неизвестное значение — ошибка программиста.
/// </summary>
internal static class ContractEnums
{
    /// <summary>Роль модели → роль контракта.</summary>
    public static UserRoleDto ToContract(UserRole role) => role switch
    {
        UserRole.Employee => UserRoleDto.Employee,
        UserRole.Admin => UserRoleDto.Admin,
        _ => throw Unknown(role)
    };

    /// <summary>Роль контракта → роль модели.</summary>
    public static UserRole ToModel(UserRoleDto role) => role switch
    {
        UserRoleDto.Employee => UserRole.Employee,
        UserRoleDto.Admin => UserRole.Admin,
        _ => throw Unknown(role)
    };

    /// <summary>Метка модели → метка контракта.</summary>
    public static UserTagDto ToContract(UserTag tag) => tag switch
    {
        UserTag.Disability => UserTagDto.Disability,
        UserTag.ElectricVehicle => UserTagDto.ElectricVehicle,
        _ => throw Unknown(tag)
    };

    /// <summary>Метка контракта → метка модели.</summary>
    public static UserTag ToModel(UserTagDto tag) => tag switch
    {
        UserTagDto.Disability => UserTag.Disability,
        UserTagDto.ElectricVehicle => UserTag.ElectricVehicle,
        _ => throw Unknown(tag)
    };

    /// <summary>Статус места модели → статус места контракта.</summary>
    public static SpotStatusDto ToContract(SpotStatus status) => status switch
    {
        SpotStatus.Free => SpotStatusDto.Free,
        SpotStatus.Occupied => SpotStatusDto.Occupied,
        SpotStatus.Unavailable => SpotStatusDto.Unavailable,
        SpotStatus.Mutual => SpotStatusDto.Mutual,
        SpotStatus.Questioned => SpotStatusDto.Questioned,
        _ => throw Unknown(status)
    };

    /// <summary>Статус места контракта → статус места модели.</summary>
    public static SpotStatus ToModel(SpotStatusDto status) => status switch
    {
        SpotStatusDto.Free => SpotStatus.Free,
        SpotStatusDto.Occupied => SpotStatus.Occupied,
        SpotStatusDto.Unavailable => SpotStatus.Unavailable,
        SpotStatusDto.Mutual => SpotStatus.Mutual,
        SpotStatusDto.Questioned => SpotStatus.Questioned,
        _ => throw Unknown(status)
    };

    /// <summary>Результат синхронизации модели → результат контракта.</summary>
    public static SyncResultDto ToContract(SyncResult result) => result switch
    {
        SyncResult.Accepted => SyncResultDto.Accepted,
        SyncResult.Rejected => SyncResultDto.Rejected,
        SyncResult.Conflict => SyncResultDto.Conflict,
        _ => throw Unknown(result)
    };

    /// <summary>Результат синхронизации контракта → результат модели.</summary>
    public static SyncResult ToModel(SyncResultDto result) => result switch
    {
        SyncResultDto.Accepted => SyncResult.Accepted,
        SyncResultDto.Rejected => SyncResult.Rejected,
        SyncResultDto.Conflict => SyncResult.Conflict,
        _ => throw Unknown(result)
    };

    /// <summary>Статус брони модели → статус брони контракта.</summary>
    public static BookingStatusDto ToContract(BookingStatus status) => status switch
    {
        BookingStatus.Active => BookingStatusDto.Active,
        BookingStatus.ExtensionOffered => BookingStatusDto.ExtensionOffered,
        BookingStatus.Assigned => BookingStatusDto.Assigned,
        BookingStatus.Completed => BookingStatusDto.Completed,
        BookingStatus.Cancelled => BookingStatusDto.Cancelled,
        BookingStatus.Expired => BookingStatusDto.Expired,
        _ => throw Unknown(status)
    };

    /// <summary>Статус брони контракта → статус брони модели.</summary>
    public static BookingStatus ToModel(BookingStatusDto status) => status switch
    {
        BookingStatusDto.Active => BookingStatus.Active,
        BookingStatusDto.ExtensionOffered => BookingStatus.ExtensionOffered,
        BookingStatusDto.Assigned => BookingStatus.Assigned,
        BookingStatusDto.Completed => BookingStatus.Completed,
        BookingStatusDto.Cancelled => BookingStatus.Cancelled,
        BookingStatusDto.Expired => BookingStatus.Expired,
        _ => throw Unknown(status)
    };

    /// <summary>Тип уведомления модели → тип уведомления контракта.</summary>
    public static NotificationTypeDto ToContract(NotificationType type) => type switch
    {
        NotificationType.BookingReminder => NotificationTypeDto.BookingReminder,
        NotificationType.BookingExtensionOffered => NotificationTypeDto.BookingExtensionOffered,
        NotificationType.BookingEnded => NotificationTypeDto.BookingEnded,
        NotificationType.NightConfirmationRequested => NotificationTypeDto.NightConfirmationRequested,
        NotificationType.MoveRequested => NotificationTypeDto.MoveRequested,
        NotificationType.SpotReleased => NotificationTypeDto.SpotReleased,
        NotificationType.ConflictDetected => NotificationTypeDto.ConflictDetected,
        NotificationType.ConflictResolved => NotificationTypeDto.ConflictResolved,
        _ => throw Unknown(type)
    };

    /// <summary>Тип уведомления контракта → тип уведомления модели.</summary>
    public static NotificationType ToModel(NotificationTypeDto type) => type switch
    {
        NotificationTypeDto.BookingReminder => NotificationType.BookingReminder,
        NotificationTypeDto.BookingExtensionOffered => NotificationType.BookingExtensionOffered,
        NotificationTypeDto.BookingEnded => NotificationType.BookingEnded,
        NotificationTypeDto.NightConfirmationRequested => NotificationType.NightConfirmationRequested,
        NotificationTypeDto.MoveRequested => NotificationType.MoveRequested,
        NotificationTypeDto.SpotReleased => NotificationType.SpotReleased,
        NotificationTypeDto.ConflictDetected => NotificationType.ConflictDetected,
        NotificationTypeDto.ConflictResolved => NotificationType.ConflictResolved,
        _ => throw Unknown(type)
    };

    /// <summary>Тип действия записи истории: модель → контракт.</summary>
    public static HistoryActionTypeDto ToContract(HistoryActionType value) => value switch
    {
        HistoryActionType.BookingCreated => HistoryActionTypeDto.BookingCreated,
        HistoryActionType.BookingExtensionOffered => HistoryActionTypeDto.BookingExtensionOffered,
        HistoryActionType.BookingExtended => HistoryActionTypeDto.BookingExtended,
        HistoryActionType.BookingAssigned => HistoryActionTypeDto.BookingAssigned,
        HistoryActionType.BookingCancelled => HistoryActionTypeDto.BookingCancelled,
        HistoryActionType.BookingExpired => HistoryActionTypeDto.BookingExpired,
        HistoryActionType.BookingCompleted => HistoryActionTypeDto.BookingCompleted,
        HistoryActionType.SpotOccupied => HistoryActionTypeDto.SpotOccupied,
        HistoryActionType.SpotReleased => HistoryActionTypeDto.SpotReleased,
        HistoryActionType.NightQuestioned => HistoryActionTypeDto.NightQuestioned,
        HistoryActionType.NightConfirmed => HistoryActionTypeDto.NightConfirmed,
        HistoryActionType.OfflineConflictDetected => HistoryActionTypeDto.OfflineConflictDetected,
        HistoryActionType.OfflineConflictResolved => HistoryActionTypeDto.OfflineConflictResolved,
        HistoryActionType.AdminCorrection => HistoryActionTypeDto.AdminCorrection,
        _ => throw Unknown(value)
    };

    /// <summary>Тип действия записи истории: контракт → модель.</summary>
    public static HistoryActionType ToModel(HistoryActionTypeDto value) => value switch
    {
        HistoryActionTypeDto.BookingCreated => HistoryActionType.BookingCreated,
        HistoryActionTypeDto.BookingExtensionOffered => HistoryActionType.BookingExtensionOffered,
        HistoryActionTypeDto.BookingExtended => HistoryActionType.BookingExtended,
        HistoryActionTypeDto.BookingAssigned => HistoryActionType.BookingAssigned,
        HistoryActionTypeDto.BookingCancelled => HistoryActionType.BookingCancelled,
        HistoryActionTypeDto.BookingExpired => HistoryActionType.BookingExpired,
        HistoryActionTypeDto.BookingCompleted => HistoryActionType.BookingCompleted,
        HistoryActionTypeDto.SpotOccupied => HistoryActionType.SpotOccupied,
        HistoryActionTypeDto.SpotReleased => HistoryActionType.SpotReleased,
        HistoryActionTypeDto.NightQuestioned => HistoryActionType.NightQuestioned,
        HistoryActionTypeDto.NightConfirmed => HistoryActionType.NightConfirmed,
        HistoryActionTypeDto.OfflineConflictDetected => HistoryActionType.OfflineConflictDetected,
        HistoryActionTypeDto.OfflineConflictResolved => HistoryActionType.OfflineConflictResolved,
        HistoryActionTypeDto.AdminCorrection => HistoryActionType.AdminCorrection,
        _ => throw Unknown(value)
    };

    /// <summary>Исход записи истории: модель → контракт.</summary>
    public static HistoryStatusDto ToContract(HistoryStatus value) => value switch
    {
        HistoryStatus.Succeeded => HistoryStatusDto.Succeeded,
        HistoryStatus.Rejected => HistoryStatusDto.Rejected,
        HistoryStatus.Conflict => HistoryStatusDto.Conflict,
        _ => throw Unknown(value)
    };

    /// <summary>Исход записи истории: контракт → модель.</summary>
    public static HistoryStatus ToModel(HistoryStatusDto value) => value switch
    {
        HistoryStatusDto.Succeeded => HistoryStatus.Succeeded,
        HistoryStatusDto.Rejected => HistoryStatus.Rejected,
        HistoryStatusDto.Conflict => HistoryStatus.Conflict,
        _ => throw Unknown(value)
    };

    /// <summary>Вид записи истории: модель → контракт.</summary>
    public static HistoryDetailKindDto ToContract(HistoryDetailKind value) => value switch
    {
        HistoryDetailKind.Booking => HistoryDetailKindDto.Booking,
        HistoryDetailKind.OccupancyEvent => HistoryDetailKindDto.OccupancyEvent,
        HistoryDetailKind.AdminAction => HistoryDetailKindDto.AdminAction,
        _ => throw Unknown(value)
    };

    /// <summary>Вид записи истории: контракт → модель.</summary>
    public static HistoryDetailKind ToModel(HistoryDetailKindDto value) => value switch
    {
        HistoryDetailKindDto.Booking => HistoryDetailKind.Booking,
        HistoryDetailKindDto.OccupancyEvent => HistoryDetailKind.OccupancyEvent,
        HistoryDetailKindDto.AdminAction => HistoryDetailKind.AdminAction,
        _ => throw Unknown(value)
    };

    private static ArgumentOutOfRangeException Unknown<T>(T value) where T : struct, Enum =>
        new(nameof(value), value, $"У значения {typeof(T).Name}.{value} нет пары в контракте.");
}
