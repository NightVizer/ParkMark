using ParkMark.Coordination;
using ParkMark.Coordination.Bookings;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.ParkingActions;

namespace ParkMark.Input.TimeTriggers;

/// <summary>
/// Сроки броней: срок первого часа, конец окна ответа, срок продления; затем напоминания о бронях за 15 минут до срока.
/// </summary>
internal sealed class BookingDeadlineJob : ITimeTriggerJob
{
    /// <inheritdoc />
    public string Name => "booking-deadlines";

    /// <inheritdoc />
    public Task<DueRunReport> RunAsync(IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<IBookingCoordinator>().ProcessDueDeadlinesAsync(ct);
}

/// <summary>Полночь парковки: ночная проверка занятий.</summary>
internal sealed class ParkingDayChangeJob : ITimeTriggerJob
{
    /// <inheritdoc />
    public string Name => "parking-midnights";

    /// <inheritdoc />
    public Task<DueRunReport> RunAsync(IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<IParkingDayCoordinator>().ProcessDueMidnightsAsync(ct);
}

/// <summary>Повтор доставки push.</summary>
internal sealed class NotificationRetryJob : ITimeTriggerJob
{
    /// <inheritdoc />
    public string Name => "push-retries";

    /// <inheritdoc />
    public Task<DueRunReport> RunAsync(IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<INotificationCoordinator>().ProcessDueRetriesAsync(ct);
}
