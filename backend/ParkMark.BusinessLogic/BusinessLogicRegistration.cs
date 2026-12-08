using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Analytics;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.History;
using ParkMark.BusinessLogic.Notifications;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;

namespace ParkMark.BusinessLogic;

/// <summary>Регистрирует внешние контракты бизнес-логики на их внутренние реализации.</summary>
public static class BusinessLogicRegistration
{
    /// <summary>Добавляет правила бизнес-логики в контейнер; повторный вызов не дублирует регистрации.</summary>
    public static IServiceCollection AddBusinessLogic(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IUserAccessRules, UserAccessRules>();
        services.TryAddSingleton<IUserTagRules, UserTagRules>();
        services.TryAddSingleton<SpotEligibilityRules>();
        services.TryAddSingleton<SpotPriorityRules>();
        services.TryAddSingleton<ICapacityRules, CapacityRules>();
        services.TryAddSingleton<ISpotSelectionRules, SpotSelectionRules>();
        services.TryAddSingleton<IManualSpotRules, ManualSpotActionRules>();
        services.TryAddSingleton<AdminAvailabilityRules>();
        services.TryAddSingleton<AdminOccupancyRules>();
        services.TryAddSingleton<IAdminSpotRules, AdminCorrectionRules>();
        services.TryAddSingleton<INightCheckRules, NightOccupancyRules>();
        services.TryAddSingleton<OccupancyQuestionRules>();
        services.TryAddSingleton<IOccupancyReplyRules, OccupancyReplyRules>();
        services.TryAddSingleton<BookingLimitRules>();
        services.TryAddSingleton<BookingLifetimeRules>();
        services.TryAddSingleton<IBookingRules, BookingRules>();
        services.TryAddSingleton<VirtualQueueRules>();
        services.TryAddSingleton<IBookingSpotChangeRules, BookingSpotChangeRules>();
        services.TryAddSingleton<OfflineConflictRules>();
        services.TryAddSingleton<IOfflineActionRules, OfflineActionRules>();
        services.TryAddSingleton<BookingNotificationRules>();
        services.TryAddSingleton<OccupancyNotificationRules>();
        services.TryAddSingleton<ConflictNotificationRules>();
        services.TryAddSingleton<INotificationRules, NotificationRules>();
        services.TryAddSingleton<IDeliveryRetryRules, DeliveryRetryRules>();
        services.TryAddSingleton<IHistoryRecordRules, HistoryRecordRules>();
        services.TryAddSingleton<IHistoryRetentionRules, HistoryAnonymizationRules>();
        services.TryAddSingleton<OccupancyMetricsRules>();
        services.TryAddSingleton<BookingRequestClassifier>();
        services.TryAddSingleton<RequestMetricsRules>();
        services.TryAddSingleton<IAnalyticsRules, AnalyticsRules>();

        return services;
    }
}
