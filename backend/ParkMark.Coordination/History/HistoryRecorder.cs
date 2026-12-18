using ParkMark.BusinessLogic.History;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.History;

/// <summary>Событие брони для истории.</summary>
/// <param name="Action">Действие: создание, отказ без брони, предложение продления, продление, отмена, истечение.</param>
/// <param name="Status">Исход: у отказа без брони — <see cref="HistoryStatus.Rejected"/>.</param>
/// <param name="EventKey">Ключ события.</param>
/// <param name="InitiatorId">Сотрудник, вызвавший событие; у переходов по сроку — нет.</param>
/// <param name="BookingId">Бронь; у отказа без брони её нет.</param>
/// <param name="PreviousStatus">Статус брони до события.</param>
/// <param name="NewStatus">Статус брони после события.</param>
/// <param name="RefusalReasonCode">Код отказа — только у отказа без брони.</param>
internal sealed record BookingHistoryEvent(
    HistoryActionType Action,
    HistoryStatus Status,
    string EventKey,
    Guid? InitiatorId,
    Guid? BookingId,
    BookingStatus? PreviousStatus,
    BookingStatus? NewStatus,
    string? RefusalReasonCode = null);

/// <summary>Действие администратора над местом для истории.</summary>
/// <param name="Spot">Место после действия.</param>
/// <param name="PreviousStatus">Статус места до действия.</param>
/// <param name="AffectedUserId">Затронутый сотрудник: владелец занятия до действия, у назначения — получатель.</param>
/// <param name="Reason">Причина, указанная администратором.</param>
/// <param name="AdminId">Администратор — инициатор записи.</param>
/// <param name="EventKey">Ключ события.</param>
/// <param name="Action">
/// Вид действия: по нему отчёт о загрузке отличает закрытие и открытие места от других действий с теми же статусами.
/// </param>
internal sealed record AdminHistoryEvent(
    ParkingSpot Spot,
    SpotStatus PreviousStatus,
    Guid? AffectedUserId,
    string Reason,
    Guid AdminId,
    string EventKey,
    AdminActionKind Action);

/// <summary>Разрешение офлайн-конфликта для истории.</summary>
/// <param name="Spot">Место после разрешения.</param>
/// <param name="PreviousStatus">Статус места до разрешения (у решения администратора — до исправления).</param>
/// <param name="Action">Исходное офлайн-действие конфликта.</param>
/// <param name="ConflictHistoryId">Запись истории о конфликте.</param>
/// <param name="AdminId">Администратор, разрешивший конфликт; у автоматического разрешения — нет.</param>
/// <param name="Reason">Причина решения администратора.</param>
/// <param name="CorrectionHistoryId">Запись об исправлении места, на которую ссылается решение администратора.</param>
internal sealed record ConflictResolutionEvent(
    ParkingSpot Spot,
    SpotStatus PreviousStatus,
    OccupancyEvent Action,
    Guid ConflictHistoryId,
    Guid? AdminId,
    string? Reason,
    Guid? CorrectionHistoryId);

/// <summary>Запись истории в транзакции вызывающего сценария.</summary>
internal interface IHistoryRecorder
{
    /// <summary>
    /// Пишет изменение места по отметке «Занял» или «Освободить»: статусы места до и после и ссылку на отметку.
    /// Возвращает идентификатор записи или <see langword="null"/>, если правила истории событие не записывают.
    /// </summary>
    Task<Guid?> RecordOccupancyAsync(
        ScenarioScope scope,
        Guid parkingId,
        HistoryActionType action,
        ParkingSpot spot,
        SpotStatus previousStatus,
        OccupancyEvent occupancyEvent,
        CancellationToken ct);

    /// <summary>
    /// Пишет занятие места при прибытии по брони <paramref name="bookingId"/>: статусы места до и после, без отметки
    /// «Занял»; инициатор — владелец брони <paramref name="userId"/>. Возвращает идентификатор записи или
    /// <see langword="null"/>, если правила истории событие не записывают.
    /// </summary>
    Task<Guid?> RecordArrivalAsync(
        ScenarioScope scope,
        Guid parkingId,
        ParkingSpot spot,
        SpotStatus previousStatus,
        Guid bookingId,
        Guid userId,
        CancellationToken ct);

    /// <summary>
    /// Пишет освобождение места ответом владельца «уберу» на вопрос администратора <paramref name="questionId"/>:
    /// SpotReleased со статусами места до и после, без отметки; инициатор — владелец <paramref name="ownerId"/>.
    /// Возвращает идентификатор записи или <see langword="null"/>, если правила истории событие не записывают.
    /// </summary>
    Task<Guid?> RecordOwnerReplyAsync(
        ScenarioScope scope,
        Guid parkingId,
        ParkingSpot spot,
        SpotStatus previousStatus,
        Guid questionId,
        Guid ownerId,
        CancellationToken ct);

    /// <summary>
    /// Пишет событие ночной проверки места: NightQuestioned (без инициатора), NightConfirmed и SpotReleased после ответа
    /// «уехал» (инициатор — владелец занятия), со статусами места до и после и без отметки «Занял». Возвращает
    /// идентификатор записи или <see langword="null"/>, если правила истории событие не записывают.
    /// </summary>
    Task<Guid?> RecordNightAsync(
        ScenarioScope scope,
        Guid parkingId,
        HistoryActionType action,
        ParkingSpot spot,
        SpotStatus previousStatus,
        Guid? initiatorId,
        string eventKey,
        CancellationToken ct);

    /// <summary>
    /// Пишет регистрацию офлайн-конфликта — OfflineConflictDetected со статусом Conflict: место не меняется, статус до
    /// и после один; ссылка на сохранённое действие; инициатор — автор действия. Возвращает идентификатор записи или
    /// <see langword="null"/>, если правила истории событие не записывают.
    /// </summary>
    Task<Guid?> RecordConflictDetectedAsync(
        ScenarioScope scope,
        Guid parkingId,
        ParkingSpot spot,
        OccupancyEvent occupancyEvent,
        CancellationToken ct);

    /// <summary>
    /// Пишет разрешение офлайн-конфликта — OfflineConflictResolved: ссылки на конфликт и исходное действие, статусы
    /// места до и после; у решения администратора — инициатор, причина и ссылка на исправление места, у
    /// автоматического разрешения инициатора нет. Возвращает идентификатор записи или <see langword="null"/>, если
    /// правила истории событие не записывают.
    /// </summary>
    Task<Guid?> RecordConflictResolvedAsync(
        ScenarioScope scope,
        Guid parkingId,
        ConflictResolutionEvent resolution,
        CancellationToken ct);

    /// <summary>
    /// Пишет действие администратора над местом — AdminCorrection: статусы места до и после, затронутого сотрудника
    /// (владельца занятия, у назначения — получателя) и причину. Возвращает идентификатор записи или
    /// <see langword="null"/>, если правила истории событие не записывают.
    /// </summary>
    Task<Guid?> RecordAdminAsync(ScenarioScope scope, Guid parkingId, AdminHistoryEvent adminEvent, CancellationToken ct);

    /// <summary>
    /// Пишет событие брони, в том числе отказ без брони. Возвращает идентификатор записи или
    /// <see langword="null"/>, если правила истории событие не записывают.
    /// </summary>
    Task<Guid?> RecordBookingAsync(ScenarioScope scope, Guid parkingId, BookingHistoryEvent bookingEvent, CancellationToken ct);
}

/// <summary>
/// Реализует <see cref="IHistoryRecorder"/>: собирает факты, спрашивает <see cref="IHistoryRecordRules"/> и сохраняет
/// запись с парковкой и временем сценария. Несогласованные детали — ошибка координации, а не отказ сценария.
/// </summary>
internal sealed class HistoryRecorder(IHistoryRecordRules rules, IHistoryRepository history) : IHistoryRecorder
{
    /// <inheritdoc />
    public Task<Guid?> RecordOccupancyAsync(
        ScenarioScope scope,
        Guid parkingId,
        HistoryActionType action,
        ParkingSpot spot,
        SpotStatus previousStatus,
        OccupancyEvent occupancyEvent,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(occupancyEvent);
        return RecordSpotAsync(
            scope,
            parkingId,
            action,
            spot,
            previousStatus,
            EventKeys.Occupancy(occupancyEvent.Id),
            occupancyEvent.UserId,
            occupancyEvent.Id,
            ct);
    }

    /// <inheritdoc />
    public Task<Guid?> RecordArrivalAsync(
        ScenarioScope scope,
        Guid parkingId,
        ParkingSpot spot,
        SpotStatus previousStatus,
        Guid bookingId,
        Guid userId,
        CancellationToken ct) =>
        RecordSpotAsync(
            scope,
            parkingId,
            HistoryActionType.SpotOccupied,
            spot,
            previousStatus,
            EventKeys.Arrival(bookingId),
            userId,
            occupancyEventId: null,
            ct);

    /// <inheritdoc />
    public Task<Guid?> RecordOwnerReplyAsync(
        ScenarioScope scope,
        Guid parkingId,
        ParkingSpot spot,
        SpotStatus previousStatus,
        Guid questionId,
        Guid ownerId,
        CancellationToken ct) =>
        RecordSpotAsync(
            scope,
            parkingId,
            HistoryActionType.SpotReleased,
            spot,
            previousStatus,
            EventKeys.AdminReply(questionId),
            ownerId,
            occupancyEventId: null,
            ct);

    /// <inheritdoc />
    public Task<Guid?> RecordNightAsync(
        ScenarioScope scope,
        Guid parkingId,
        HistoryActionType action,
        ParkingSpot spot,
        SpotStatus previousStatus,
        Guid? initiatorId,
        string eventKey,
        CancellationToken ct) =>
        RecordSpotAsync(scope, parkingId, action, spot, previousStatus, eventKey, initiatorId, occupancyEventId: null, ct);

    /// <inheritdoc />
    public async Task<Guid?> RecordAdminAsync(
        ScenarioScope scope,
        Guid parkingId,
        AdminHistoryEvent adminEvent,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(adminEvent);

        var entryId = Guid.NewGuid();
        var details = new AdminActionHistoryDetails(
            entryId,
            adminEvent.Spot.Id,
            adminEvent.PreviousStatus,
            adminEvent.Spot.Status,
            adminEvent.AffectedUserId,
            adminEvent.Reason,
            adminEvent.Action);
        var facts = new HistoryFacts(
            entryId,
            parkingId,
            adminEvent.EventKey,
            HistoryActionType.AdminCorrection,
            HistoryStatus.Succeeded,
            scope.Now,
            adminEvent.AdminId,
            HistoryDetailKind.AdminAction,
            admin: details);
        if (!ShouldRecord(facts))
            return null;

        await history.AddAsync(new HistoryEntry(
            entryId,
            facts.ParkingId,
            facts.Action,
            facts.Status,
            facts.At,
            facts.InitiatorId,
            adminDetails: details), ct);
        return entryId;
    }

    /// <inheritdoc />
    public Task<Guid?> RecordConflictDetectedAsync(
        ScenarioScope scope,
        Guid parkingId,
        ParkingSpot spot,
        OccupancyEvent occupancyEvent,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(spot);
        ArgumentNullException.ThrowIfNull(occupancyEvent);

        var entryId = Guid.NewGuid();
        return RecordOccupancyDetailsAsync(
            scope,
            parkingId,
            HistoryActionType.OfflineConflictDetected,
            HistoryStatus.Conflict,
            new OccupancyEventHistoryDetails(
                entryId, spot.Id, spot.Status, spot.Status, occupancyEventId: occupancyEvent.Id),
            EventKeys.ConflictDetected(occupancyEvent.Id),
            occupancyEvent.UserId,
            ct);
    }

    /// <inheritdoc />
    public Task<Guid?> RecordConflictResolvedAsync(
        ScenarioScope scope,
        Guid parkingId,
        ConflictResolutionEvent resolution,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(resolution);

        var entryId = Guid.NewGuid();
        return RecordOccupancyDetailsAsync(
            scope,
            parkingId,
            HistoryActionType.OfflineConflictResolved,
            HistoryStatus.Succeeded,
            new OccupancyEventHistoryDetails(
                entryId,
                resolution.Spot.Id,
                resolution.PreviousStatus,
                resolution.Spot.Status,
                resolution.Action.Id,
                resolution.ConflictHistoryId,
                resolution.CorrectionHistoryId,
                resolution.Reason),
            EventKeys.ConflictResolved(resolution.ConflictHistoryId),
            resolution.AdminId,
            ct);
    }

    /// <summary>Пишет изменение места с деталями занятия: статусы до и после и, если есть, ссылку на отметку.</summary>
    private Task<Guid?> RecordSpotAsync(
        ScenarioScope scope,
        Guid parkingId,
        HistoryActionType action,
        ParkingSpot spot,
        SpotStatus previousStatus,
        string eventKey,
        Guid? initiatorId,
        Guid? occupancyEventId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(spot);

        var entryId = Guid.NewGuid();
        return RecordOccupancyDetailsAsync(
            scope,
            parkingId,
            action,
            HistoryStatus.Succeeded,
            new OccupancyEventHistoryDetails(
                entryId, spot.Id, previousStatus, spot.Status, occupancyEventId: occupancyEventId),
            eventKey,
            initiatorId,
            ct);
    }

    /// <summary>Пишет запись с деталями занятия, если правила истории её записывают; идентификатор записи — из деталей.</summary>
    private async Task<Guid?> RecordOccupancyDetailsAsync(
        ScenarioScope scope,
        Guid parkingId,
        HistoryActionType action,
        HistoryStatus status,
        OccupancyEventHistoryDetails details,
        string eventKey,
        Guid? initiatorId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);

        var entryId = details.HistoryId;
        var facts = new HistoryFacts(
            entryId,
            parkingId,
            eventKey,
            action,
            status,
            scope.Now,
            initiatorId,
            HistoryDetailKind.OccupancyEvent,
            occupancy: details);

        if (!ShouldRecord(facts))
            return null;

        await history.AddAsync(new HistoryEntry(
            entryId,
            facts.ParkingId,
            action,
            facts.Status,
            facts.At,
            facts.InitiatorId,
            occupancyDetails: details), ct);
        return entryId;
    }

    /// <inheritdoc />
    public async Task<Guid?> RecordBookingAsync(
        ScenarioScope scope,
        Guid parkingId,
        BookingHistoryEvent bookingEvent,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(bookingEvent);

        var entryId = Guid.NewGuid();
        var details = new BookingHistoryDetails(
            entryId,
            bookingEvent.BookingId,
            bookingEvent.PreviousStatus,
            bookingEvent.NewStatus,
            bookingEvent.RefusalReasonCode);
        var facts = new HistoryFacts(
            entryId,
            parkingId,
            bookingEvent.EventKey,
            bookingEvent.Action,
            bookingEvent.Status,
            scope.Now,
            bookingEvent.InitiatorId,
            HistoryDetailKind.Booking,
            booking: details);
        if (!ShouldRecord(facts))
            return null;

        await history.AddAsync(new HistoryEntry(
            entryId,
            facts.ParkingId,
            facts.Action,
            facts.Status,
            facts.At,
            facts.InitiatorId,
            bookingDetails: details), ct);
        return entryId;
    }

    /// <summary>
    /// Спрашивает правила истории: <see langword="false"/> — событие не записывается; несогласованные детали —
    /// ошибка координации.
    /// </summary>
    private bool ShouldRecord(HistoryFacts facts)
    {
        var decision = rules.Record(facts);
        return decision.Outcome switch
        {
            HistoryRecordOutcome.Record => true,
            HistoryRecordOutcome.Skip => false,
            _ => throw new InvalidOperationException($"Правила истории отклонили детали записи {facts.Action}.")
        };
    }
}
