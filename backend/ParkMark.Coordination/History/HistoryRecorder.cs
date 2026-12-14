using ParkMark.BusinessLogic.History;
using ParkMark.Coordination.Scenarios;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.History;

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

        var decision = rules.Record(facts);
        switch (decision.Outcome)
        {
            case HistoryRecordOutcome.Skip:
                return null;
            case HistoryRecordOutcome.InvalidFacts:
                throw new InvalidOperationException($"Правила истории отклонили детали записи {action}.");
        }

        await history.AddAsync(new HistoryEntry(
            entryId,
            decision.ParkingId,
            action,
            facts.Status,
            facts.At,
            facts.InitiatorId,
            occupancyDetails: details), ct);
        return entryId;
    }
}
