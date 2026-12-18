using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Notifications;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Notifications;

/// <summary>
/// Исходящая очередь уведомлений: уведомления создаются в транзакции сценария по фактически применённому исходу, push
/// по ним уходит после фиксации, один раз на сценарий. Вместе с уведомлением ставится страховочное задание повтора
/// доставки: так уведомление не теряется, если итог первой отправки не записан. Единственный вызывающий правила
/// уведомлений. Повтор события с тем же ключом дедупликации — сохранённого раньше или переданного этим же сценарием —
/// второго уведомления не создаёт.
/// </summary>
internal interface INotificationOutbox
{
    /// <summary>
    /// Создаёт уведомления владельцу брони по применённому решению <paramref name="decision"/>: предложение продления,
    /// истечение, отмена «Мест нет». Повтор события с тем же ключом второго уведомления не создаёт.
    /// </summary>
    Task AddForBookingAsync(
        ScenarioScope scope,
        Booking booking,
        BookingDecision decision,
        Parking parking,
        string eventKey,
        Guid? historyId,
        CancellationToken ct);

    /// <summary>
    /// Создаёт уведомления по применённому решению администратора или ответу владельца: владельцам занятий — вопрос
    /// администратора (нужен <paramref name="questionId"/>) и сообщения об освобождении места, задавшему вопрос
    /// администратору — ответ владельца, если он ещё администратор. Уведомление связано с местом и вопросом через
    /// запись истории <paramref name="historyId"/>.
    /// </summary>
    Task AddForAdminCorrectionAsync(
        ScenarioScope scope,
        AdminCorrectionDecision decision,
        Guid? questionId,
        string eventKey,
        Guid? historyId,
        CancellationToken ct);

    /// <summary>
    /// Создаёт уведомления владельцу занятия по применённому решению ночной проверки: ночной вопрос (нужен
    /// <paramref name="questionId"/>) или итог ответа «уехал». Уведомление связано с местом и вопросом через запись
    /// истории <paramref name="historyId"/>.
    /// </summary>
    Task AddForNightCheckAsync(
        ScenarioScope scope,
        NightOccupancyDecision decision,
        Guid? questionId,
        string eventKey,
        Guid? historyId,
        CancellationToken ct);

    /// <summary>
    /// Создаёт уведомления администраторам по применённому исходу офлайн-конфликта: регистрация конфликта или его
    /// автоматическое разрешение — всем, ручное разрешение — всем, кроме разрешившего. Уведомление связано с местом
    /// через запись истории <paramref name="historyId"/>.
    /// </summary>
    Task AddForConflictAsync(
        ScenarioScope scope,
        OfflineActionDecision decision,
        string eventKey,
        Guid? historyId,
        CancellationToken ct);
}

/// <summary>Реализует <see cref="INotificationOutbox"/>.</summary>
internal sealed class NotificationOutbox(
    INotificationRepository notifications,
    ISchedulerRepository scheduler,
    INotificationRules rules,
    IUserRepository users,
    PushDelivery delivery) : INotificationOutbox
{
    private const string PushKey = "push";

    /// <inheritdoc />
    public Task AddForBookingAsync(
        ScenarioScope scope,
        Booking booking,
        BookingDecision decision,
        Parking parking,
        string eventKey,
        Guid? historyId,
        CancellationToken ct) =>
        AddAsync(scope, rules.ForBooking(booking, decision, parking, eventKey), historyId, ct);

    /// <inheritdoc />
    public async Task AddForAdminCorrectionAsync(
        ScenarioScope scope,
        AdminCorrectionDecision decision,
        Guid? questionId,
        string eventKey,
        Guid? historyId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);

        // Администраторы нужны только ответу владельца: его получает задавший вопрос, если он ещё администратор.
        IReadOnlySet<Guid> adminIds = decision.AdminReplyRecipientId is null
            ? new HashSet<Guid>()
            : await AdminIdsAsync(ct);
        await AddAsync(scope, rules.ForAdminCorrection(decision, questionId, adminIds, eventKey), historyId, ct);
    }

    /// <inheritdoc />
    public Task AddForNightCheckAsync(
        ScenarioScope scope,
        NightOccupancyDecision decision,
        Guid? questionId,
        string eventKey,
        Guid? historyId,
        CancellationToken ct) =>
        AddAsync(scope, rules.ForNightCheck(decision, questionId, eventKey), historyId, ct);

    /// <inheritdoc />
    public async Task AddForConflictAsync(
        ScenarioScope scope,
        OfflineActionDecision decision,
        string eventKey,
        Guid? historyId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(decision);

        await AddAsync(scope, rules.ForConflict(decision, await AdminIdsAsync(ct), eventKey), historyId, ct);
    }

    /// <summary>Действующие администраторы по роли из БД: разжалованных и удалённых среди них нет.</summary>
    private async Task<IReadOnlySet<Guid>> AdminIdsAsync(CancellationToken ct) =>
        (await users.GetByRoleAsync(UserRole.Admin, ct)).Select(admin => admin.Id).ToHashSet();

    private async Task AddAsync(
        ScenarioScope scope,
        IReadOnlyList<NotificationDecision> decisions,
        Guid? historyId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);

        foreach (var decision in decisions)
        {
            // Повтор события в этом же сценарии виден только области сценария, сохранённое раньше — только БД.
            if (!scope.MarkNotificationKey(decision.RecipientId, decision.DedupKey)
                || await notifications.ExistsByDedupKeyAsync(decision.RecipientId, decision.DedupKey, ct))
                continue;

            var notification = new Notification(
                decision.RecipientId,
                decision.Type,
                decision.Title,
                decision.Body,
                decision.DedupKey,
                scope.Now,
                historyId,
                decision.Reason);
            await notifications.AddAsync(notification, ct);
            var guard = ScheduledTrigger.ForNotificationRetry(
                notification.Id, scope.Now + PushDelivery.FirstAttemptGuardDelay);
            await scheduler.AddAsync(guard, ct);
            scope.AddNotification(notification.Id, guard.Id);
        }

        if (scope.Deliveries.Count > 0)
            scope.AfterCommitOnce(PushKey, token => delivery.DispatchAsync(scope.Deliveries.ToArray(), token));
    }
}
