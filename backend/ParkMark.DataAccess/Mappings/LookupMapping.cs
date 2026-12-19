using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ParkMark.DataAccess.Lookups;
using ParkMark.Models;

namespace ParkMark.DataAccess.Mappings;

public class LookupMapping
{
    private static readonly IReadOnlyDictionary<SpotStatus, Guid> SpotStatusIds =
        new Dictionary<SpotStatus, Guid>
        {
            [SpotStatus.Free] = Guid.Parse("f59a8f69-ef54-40da-9d32-35fd346cfe36"),
            [SpotStatus.Occupied] = Guid.Parse("64ec4ee4-c75d-41aa-8ac4-7c668d552aac"),
            [SpotStatus.Unavailable] = Guid.Parse("767a18e3-d797-4d98-a1b9-6e66d9e6dbc2"),
            [SpotStatus.Mutual] = Guid.Parse("56eba99b-9d08-474d-a704-04a01dc4149a"),
            [SpotStatus.Questioned] = Guid.Parse("b73e0923-4aed-4ebf-a81e-3c89e01ed0cf")
        };
    private static readonly IReadOnlyDictionary<UserRole, Guid> UserRoleIds =
        new Dictionary<UserRole, Guid>
        {
            [UserRole.Employee] = Guid.Parse("fe9790c3-734d-4d85-9b4e-0ceda2f538d6"),
            [UserRole.Admin] = Guid.Parse("93d57eda-e749-42bb-9bc1-f4ef72476090")
        };
    private static readonly IReadOnlyDictionary<UserTag, Guid> UserTagIds =
        new Dictionary<UserTag, Guid>
        {
            [UserTag.Disability] = Guid.Parse("a71c04e9-2bf3-4f85-9e18-7c624db0a356"),
            [UserTag.ElectricVehicle] = Guid.Parse("d39e57b2-6a84-41cf-b305-f08d2e794c61")
        };

    private static readonly IReadOnlyDictionary<SpotTag, Guid> SpotTagIds =
        new Dictionary<SpotTag, Guid>
        {
            [SpotTag.Invalid] = Guid.Parse("7f16b2c8-1a43-4fd9-8be2-6ccc28fea157"),
            [SpotTag.ElectricVehicleCharging] = Guid.Parse("e4b7f035-5962-4c0f-a39b-671e2dc8fd84")
        };

    private static readonly IReadOnlyDictionary<BookingStatus, Guid> BookingStatusIds =
        new Dictionary<BookingStatus, Guid>
        {
            [BookingStatus.Active] = Guid.Parse("47b02d9b-ecae-4eff-9b94-1ef21669c1cc"),
            [BookingStatus.ExtensionOffered] = Guid.Parse("75f6dba1-8599-455d-8d7f-eb4b84012cdb"),
            [BookingStatus.Assigned] = Guid.Parse("50b2e262-08e5-4e50-a4dd-a337f28405bb"),
            [BookingStatus.Completed] = Guid.Parse("cf08d3a2-238b-4152-a973-0b611dcf46f4"),
            [BookingStatus.Cancelled] = Guid.Parse("aeb52886-6433-42de-9d04-eed21dffe1ae"),
            [BookingStatus.Expired] = Guid.Parse("cda0b0af-7b46-4604-95e4-bd5ce3e6b20a")
        };

    private static readonly IReadOnlyDictionary<BookingEndReason, string> BookingEndReasonStrings =
        new Dictionary<BookingEndReason, string>
        {
            [BookingEndReason.NoSpots] = "no_spots",
            [BookingEndReason.UserRequested] = "user_requested",
            [BookingEndReason.AdminRequested] = "admin_requested"
        };
    private static readonly IReadOnlyDictionary<AdminActionKind, string> AdminActionKindStrings =
        new Dictionary<AdminActionKind, string>
        {
            [AdminActionKind.Close] = "close",
            [AdminActionKind.Reopen] = "reopen",
            [AdminActionKind.Release] = "release",
            [AdminActionKind.ReleaseWithoutAsking] = "release_without_asking",
            [AdminActionKind.Assign] = "assign"
        };
    private static readonly IReadOnlyDictionary<OccupancyStatus, Guid> OccupancyStatusIds =
        new Dictionary<OccupancyStatus, Guid>
        {
            [OccupancyStatus.Occupy] = Guid.Parse("2cb2b947-52f3-4f3f-82ba-c2a9237ad62b"),
            [OccupancyStatus.Release] = Guid.Parse("9cea2641-bc27-45be-af79-2a6192f35d8e")
        };
    private static readonly IReadOnlyDictionary<OccupancySource, Guid> OccupancySourceIds =
        new Dictionary<OccupancySource, Guid>
        {
            [OccupancySource.Online] = Guid.Parse("1e90657b-e4f7-482a-859b-49dd7f56a563"),
            [OccupancySource.Offline] = Guid.Parse("d7c31ce8-84cf-46aa-915d-e175f09ea82b")
        };
    private static readonly IReadOnlyDictionary<SyncResult, Guid> SyncResultIds =
        new Dictionary<SyncResult, Guid>
        {
            [SyncResult.Accepted] = Guid.Parse("845bd6b3-c760-46ef-a09a-3bd0582f2c94"),
            [SyncResult.Rejected] = Guid.Parse("b2c3ad56-6d3b-4fa8-bd71-f3579d60d2ce"),
            [SyncResult.Conflict] = Guid.Parse("4f6b8ca5-5a76-41e2-a8c0-637db605c049")
        };
    private static readonly IReadOnlyDictionary<HistoryDetailKind, Guid> HistoryDetailKindIds =
    new Dictionary<HistoryDetailKind, Guid>
    {
        [HistoryDetailKind.Booking] = Guid.Parse("ce86f4a8-821d-4556-b531-2335e72a912b"),
        [HistoryDetailKind.OccupancyEvent] = Guid.Parse("faea64bb-eb43-4af4-8ad6-eca31f18b39e"),
        [HistoryDetailKind.AdminAction] = Guid.Parse("bf7d1dcc-8489-4ad0-9bbf-6df3912ceb71")
    };

    private static readonly IReadOnlyDictionary<HistoryActionType, Guid> HistoryActionTypeIds =
    new Dictionary<HistoryActionType, Guid>
    {
        [HistoryActionType.BookingCreated] = Guid.Parse("3043b9e3-aa7a-40d0-9eae-e2c0e68d9b04"),
        [HistoryActionType.BookingExtensionOffered] = Guid.Parse("58da45b8-28a3-446e-ab74-2486437c534f"),
        [HistoryActionType.BookingExtended] = Guid.Parse("fcb97111-460f-493b-834f-7f47f2860e28"),
        [HistoryActionType.BookingAssigned] = Guid.Parse("cf40c98a-7a9f-4c7b-a6bd-2c7350423a00"),
        [HistoryActionType.BookingCancelled] = Guid.Parse("860aac99-810d-44b0-957d-bdf4df1c2cc7"),
        [HistoryActionType.BookingExpired] = Guid.Parse("e2ebd728-3de5-4d2a-a68e-4a36beff9e75"),
        [HistoryActionType.BookingCompleted] = Guid.Parse("17faed89-87b8-4e5d-a6b5-fa4266ca3b1b"),
        [HistoryActionType.SpotOccupied] = Guid.Parse("5e4d6626-af18-4d64-88b3-d6ad4900af7d"),
        [HistoryActionType.SpotReleased] = Guid.Parse("18eb21ac-df52-40ee-b2d3-31b5c3021e88"),
        [HistoryActionType.NightQuestioned] = Guid.Parse("13241e40-6152-41a3-bbae-be8d474ddab5"),
        [HistoryActionType.NightConfirmed] = Guid.Parse("7cd0201e-0713-44ca-8250-de9714563f6a"),
        [HistoryActionType.OfflineConflictDetected] = Guid.Parse("02043250-53ab-462b-98ec-2e45a18e855f"),
        [HistoryActionType.OfflineConflictResolved] = Guid.Parse("eb7ac655-9359-418f-90cc-78b239fe8d4c"),
        [HistoryActionType.AdminCorrection] = Guid.Parse("ad00a5c8-c72d-47c8-b220-b25e8a0d0cec")
    };

    private static readonly IReadOnlyDictionary<HistoryStatus, Guid> HistoryStatusIds =
    new Dictionary<HistoryStatus, Guid>
    {
        [HistoryStatus.Succeeded] = Guid.Parse("267b22f3-df11-4d26-b675-2e26ef3d6987"),
        [HistoryStatus.Rejected] = Guid.Parse("34d9fd1f-955a-4eaf-9c08-fdf61a1517ac"),
        [HistoryStatus.Conflict] = Guid.Parse("70215091-fc5f-4a3f-85cc-7dd05ff77a73")
    };

    private static readonly IReadOnlyDictionary<NotificationType, Guid> NotificationTypeIds =
    new Dictionary<NotificationType, Guid>
    {
        [NotificationType.BookingReminder] = Guid.Parse("b73a8d48-0059-4e0d-b150-562e242da10f"),
        [NotificationType.BookingExtensionOffered] = Guid.Parse("360e7036-f273-4062-a438-99bbce8b8495"),
        [NotificationType.BookingEnded] = Guid.Parse("3a353f9e-846e-44b0-9a94-a60c24638b10"),
        [NotificationType.NightConfirmationRequested] = Guid.Parse("53b0a0b3-dcae-4391-add4-c1bb662ab05b"),
        [NotificationType.MoveRequested] = Guid.Parse("d42d54ee-4895-4580-a6c0-4d7f31298833"),
        [NotificationType.SpotReleased] = Guid.Parse("f2570328-7710-4855-9f91-c52a260ad09c"),
        [NotificationType.ConflictDetected] = Guid.Parse("81b18835-ca19-4ff2-aa70-b5ffa283df02"),
        [NotificationType.ConflictResolved] = Guid.Parse("e6a24a13-d9e7-4647-ad50-f455510b6287"),
        [NotificationType.MoveAnswered] = Guid.Parse("18fd7279-0f18-42e8-8db3-907c09c3658b")
    };

    private static readonly IReadOnlyDictionary<NotificationStatus, Guid> NotificationStatusIds =
        new Dictionary<NotificationStatus, Guid>
        {
            [NotificationStatus.Pending] = Guid.Parse("859ceaf2-47b2-4ee4-8862-9fa0abc5a800"),
            [NotificationStatus.Sent] = Guid.Parse("a50aa79b-596a-4d0e-a0a9-684960b4257e"),
            [NotificationStatus.Read] = Guid.Parse("569224f7-0ce1-4730-8459-d8bb3d73b587"),
            [NotificationStatus.Undelivered] = Guid.Parse("beadf1b7-7d62-4c78-81be-6246138770f5")
        };

    private static readonly IReadOnlyDictionary<SchedulerJobType, Guid> SchedulerJobTypeIds =
        new Dictionary<SchedulerJobType, Guid>
        {
            [SchedulerJobType.BookingDeadline] = Guid.Parse("0fb38c68-2966-4dae-b7e9-3ab4024aced9"),
            [SchedulerJobType.SpotCheck] = Guid.Parse("35c5f597-c2d9-41f0-8ef7-431594fce3ef"),
            [SchedulerJobType.ParkingMidnight] = Guid.Parse("2da3db4a-62ad-4404-863c-874e904a3e96"),
            [SchedulerJobType.NotificationRetry] = Guid.Parse("8fdebae1-c80d-4184-a2b9-df76a376614a"),
            [SchedulerJobType.BookingReminder] = Guid.Parse("57d0b2c4-2fab-4899-ab3d-aaa0188b29f7")
        };

    private static readonly IReadOnlyDictionary<SchedulerStatus, Guid> SchedulerStatusIds =
        new Dictionary<SchedulerStatus, Guid>
        {
            [SchedulerStatus.Cancel] = Guid.Parse("c985482b-2d56-44f6-8fae-a2e21cffc2bd"),
            [SchedulerStatus.Pending] = Guid.Parse("50a4916a-2f44-44bb-b622-ab85b5695ae6"),
            [SchedulerStatus.Handled] = Guid.Parse("8ce7cbf5-4edd-4769-a7cf-93cabb5c7676")
        };


    private static readonly IReadOnlyDictionary<Guid, SpotStatus> SpotStatusesById =
        SpotStatusIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, UserRole> UserRolesById =
        UserRoleIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, UserTag> UserTagsById =
        UserTagIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, SpotTag> SpotTagsById =
        SpotTagIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, BookingStatus> BookingStatusesById =
        BookingStatusIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<string, BookingEndReason> BookingEndReasonsByString =
        BookingEndReasonStrings.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<string, AdminActionKind> AdminActionKindsByString =
        AdminActionKindStrings.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, OccupancyStatus> OccupancyStatusesById =
        OccupancyStatusIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, OccupancySource> OccupancySourcesById =
        OccupancySourceIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, SyncResult> SyncResultsById =
        SyncResultIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, HistoryDetailKind> HistoryDetailsById =
        HistoryDetailKindIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, HistoryActionType> HistoryActionTypesById =
        HistoryActionTypeIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, HistoryStatus> HistoryStatusesById =
        HistoryStatusIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, NotificationStatus> NotificationStatusesById =
        NotificationStatusIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, NotificationType> NotificationTypesById =
        NotificationTypeIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, SchedulerJobType> SchedulerJobTypesById =
        SchedulerJobTypeIds.ToDictionary(entry => entry.Value, entry => entry.Key);
    private static readonly IReadOnlyDictionary<Guid, SchedulerStatus> SchedulerStatusesById =
        SchedulerStatusIds.ToDictionary(entry => entry.Value, entry => entry.Key);


    /// <summary>Постоянный GUID строки справочника <c>spot_tag</c> для метки места.</summary>
    public static Guid SpotTagId(SpotTag tag) => SpotTagIds[tag];

    internal static readonly ValueConverter<SpotStatus, Guid> SpotStatusConverter = new(
        status => SpotStatusIds[status],
        id => SpotStatusesById[id]);
    internal static readonly ValueConverter<UserRole, Guid> UserRoleConverter = new(
        role => UserRoleIds[role],
        id => UserRolesById[id]);
    internal static readonly ValueConverter<UserTag, Guid> UserTagConverter = new(
        role => UserTagIds[role],
        id => UserTagsById[id]);
    internal static readonly ValueConverter<SpotTag, Guid> SpotTagConverter = new(
        role => SpotTagIds[role],
        id => SpotTagsById[id]);
    internal static readonly ValueConverter<BookingStatus, Guid> BookingStatusConverter = new(
        status => BookingStatusIds[status],
        id => BookingStatusesById[id]);
    internal static readonly ValueConverter<BookingEndReason, string> BookingEndReasonConverter = new(
        reason => BookingEndReasonStrings[reason],
        code => BookingEndReasonsByString[code]);
    internal static readonly ValueConverter<AdminActionKind, string> AdminActionKindConverter = new(
        kind => AdminActionKindStrings[kind],
        code => AdminActionKindsByString[code]);
    internal static readonly ValueConverter<OccupancyStatus, Guid> OccupancyStatusConverter = new(
        status => OccupancyStatusIds[status],
        id => OccupancyStatusesById[id]);
    internal static readonly ValueConverter<OccupancySource, Guid> OccupancySourceConverter = new(
        status => OccupancySourceIds[status],
        id => OccupancySourcesById[id]);
    internal static readonly ValueConverter<SyncResult, Guid> SyncResultConverter = new(
        status => SyncResultIds[status],
        id => SyncResultsById[id]);
    internal static readonly ValueConverter<HistoryDetailKind, Guid> HistoryDetailConverter = new(
        kind => HistoryDetailKindIds[kind],
        id => HistoryDetailsById[id]);
    internal static readonly ValueConverter<HistoryActionType, Guid> HistoryActionTypeConverter = new(
        type => HistoryActionTypeIds[type],
        id => HistoryActionTypesById[id]);
    internal static readonly ValueConverter<HistoryStatus, Guid> HistoryStatusConverter = new(
        status => HistoryStatusIds[status],
        id => HistoryStatusesById[id]);
    internal static readonly ValueConverter<NotificationStatus, Guid> NotificationStatusConverter = new(
        status => NotificationStatusIds[status],
        id => NotificationStatusesById[id]);
    internal static readonly ValueConverter<NotificationType, Guid> NotificationTypeConverter = new(
        type => NotificationTypeIds[type],
        id => NotificationTypesById[id]);
    internal static readonly ValueConverter<SchedulerJobType, Guid> SchedulerJobTypeConverter = new(
        type => SchedulerJobTypeIds[type],
        id => SchedulerJobTypesById[id]);
    internal static readonly ValueConverter<SchedulerStatus, Guid> SchedulerStatusConverter = new(
        status => SchedulerStatusIds[status],
        id => SchedulerStatusesById[id]);
}
