using Microsoft.Extensions.DependencyInjection;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Notifications;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>
/// Настоящие правила уведомлений, каждое решение которых передаётся дважды: так сценарий дважды передаёт в очередь
/// уведомлений одно и то же событие с одним ключом дедупликации (Р4). Ключи берутся у настоящих правил.
/// </summary>
public sealed class RepeatingNotificationRules(INotificationRules rules) : INotificationRules
{
    /// <summary>Заменяет зарегистрированные правила уведомлений обёрткой над ними.</summary>
    public static void Install(IServiceCollection services)
    {
        var original = services.Single(descriptor => descriptor.ServiceType == typeof(INotificationRules));
        var implementation = original.ImplementationType
            ?? throw new InvalidOperationException("Правила уведомлений зарегистрированы не типом.");
        services.Remove(original);
        services.AddSingleton<INotificationRules>(provider => new RepeatingNotificationRules(
            (INotificationRules)ActivatorUtilities.CreateInstance(provider, implementation)));
    }

    /// <inheritdoc />
    public IReadOnlyList<NotificationDecision> ForBooking(
        Booking booking, BookingDecision change, Parking parking, string eventKey) =>
        Twice(rules.ForBooking(booking, change, parking, eventKey));

    /// <inheritdoc />
    public IReadOnlyList<NotificationDecision> ForNightCheck(
        NightOccupancyDecision change, Guid? questionId, string eventKey) =>
        Twice(rules.ForNightCheck(change, questionId, eventKey));

    /// <inheritdoc />
    public IReadOnlyList<NotificationDecision> ForAdminCorrection(
        AdminCorrectionDecision change, Guid? questionId, IReadOnlySet<Guid> adminIds, string eventKey) =>
        Twice(rules.ForAdminCorrection(change, questionId, adminIds, eventKey));

    /// <inheritdoc />
    public IReadOnlyList<NotificationDecision> ForConflict(
        OfflineActionDecision change, IReadOnlySet<Guid> adminIds, string eventKey) =>
        Twice(rules.ForConflict(change, adminIds, eventKey));

    private static IReadOnlyList<NotificationDecision> Twice(IReadOnlyList<NotificationDecision> decisions) =>
        [.. decisions, .. decisions];
}
