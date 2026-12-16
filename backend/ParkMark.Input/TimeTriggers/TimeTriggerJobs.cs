using ParkMark.Coordination;
using ParkMark.Coordination.Bookings;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.ParkingActions;

namespace ParkMark.Input.TimeTriggers;

/// <summary>Сроки броней: срок первого часа, конец окна ответа, срок продления.</summary>
internal sealed class BookingDeadlineJob : ITimeTriggerJob
{
    /// <inheritdoc />
    public string Name => "booking-deadlines";

    /// <inheritdoc />
    public Task<DueRunReport> RunAsync(IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<IBookingCoordinator>().ProcessDueDeadlinesAsync(ct);
}

/// <summary>Полночь парковки: смена парковочного дня и ночной вопрос.</summary>
internal sealed class ParkingDayChangeJob : ITimeTriggerJob
{
    /// <inheritdoc />
    public string Name => "parking-midnights";

    /// <inheritdoc />
    public Task<DueRunReport> RunAsync(IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<IParkingDayCoordinator>().ProcessDueMidnightsAsync(ct);
}

/// <summary>Повторы доставки push.</summary>
internal sealed class NotificationRetryJob : ITimeTriggerJob
{
    /// <inheritdoc />
    public string Name => "push-retries";

    /// <inheritdoc />
    public Task<DueRunReport> RunAsync(IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<INotificationCoordinator>().ProcessDueRetriesAsync(ct);
}
