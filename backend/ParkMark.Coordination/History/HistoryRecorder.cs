using ParkMark.BusinessLogic.History;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.History;

/// <summary>Событие брони для истории.</summary>
/// <param name="Action">Действие: создание, отказ в создании, предложение продления, продление, отмена, истечение.</param>
/// <param name="Status">Исход: у отказа в создании — <see cref="HistoryStatus.Rejected"/>.</param>
/// <param name="EventKey">Ключ события.</param>
/// <param name="InitiatorId">Сотрудник, вызвавший событие; у переходов по сроку — нет.</param>
/// <param name="BookingId">Бронь; у отказа в создании брони нет.</param>
/// <param name="PreviousStatus">Статус брони до события.</param>
/// <param name="NewStatus">Статус брони после события.</param>
/// <param name="RefusalReasonCode">Код отказа — только у отказа в создании.</param>
internal sealed record BookingHistoryEvent(
    HistoryActionType Action,
    HistoryStatus Status,
    string EventKey,
    Guid? InitiatorId,
    Guid? BookingId,
    BookingStatus? PreviousStatus,
    BookingStatus? NewStatus,
    string? RefusalReasonCode = null);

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
    /// Пишет событие брони, в том числе отказ в создании без брони. Возвращает идентификатор записи или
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
    public async Task<Guid?> RecordOccupancyAsync(
        ScenarioScope scope,
        Guid parkingId,
        HistoryActionType action,
        ParkingSpot spot,
        SpotStatus previousStatus,
        OccupancyEvent occupancyEvent,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(spot);
        ArgumentNullException.ThrowIfNull(occupancyEvent);

        var entryId = Guid.NewGuid();
        var details = new OccupancyEventHistoryDetails(
            entryId, spot.Id, previousStatus, spot.Status, occupancyEventId: occupancyEvent.Id);
        var facts = new HistoryFacts(
            entryId,
            parkingId,
            EventKeys.Occupancy(occupancyEvent.Id),
            action,
            HistoryStatus.Succeeded,
            scope.Now,
            occupancyEvent.UserId,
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
