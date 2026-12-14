using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.History;
using ParkMark.Coordination.Scenarios;
using ParkMark.ExternalChannels.Map;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.SpotChanges;

/// <summary>Итог изменения места.</summary>
/// <param name="HistoryId">Главная запись истории изменения или <see langword="null"/>, если она не записана.</param>
/// <param name="ChangedSpotIds">Изменённые места.</param>
internal sealed record SpotChangeResult(Guid? HistoryId, IReadOnlyList<Guid> ChangedSpotIds);

/// <summary>
/// Согласование изменений места: изменение и его последствия применяются в транзакции вызывающего сценария, а сигнал
/// «карта изменилась» уходит один раз на сценарий после фиксации. Транзакцию не открывает и не фиксирует.
/// </summary>
internal interface ISpotChangeCoordinator
{
    /// <summary>
    /// Применяет решение правил о «Занял» или «Освободить» по сохранённой отметке <paramref name="occupancyEvent"/>:
    /// меняет место, пишет историю SpotOccupied или SpotReleased и регистрирует сигнал карты.
    /// </summary>
    Task<SpotChangeResult> ApplyManualAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        ActorState actor,
        SpotDecision decision,
        OccupancyEvent occupancyEvent,
        CancellationToken ct);

    /// <summary>
    /// Отмена или истечение брони сняли её скрытое закрепление: освободившееся место получает первая подходящая бронь
    /// виртуальной очереди. Закрепление скрыто, поэтому статус брони не меняется, в историю это не пишется, а карта не
    /// меняется.
    /// </summary>
    void ReleaseHold(ScenarioScope scope, ParkingSnapshot snapshot);
}

/// <summary>
/// Реализует <see cref="ISpotChangeCoordinator"/>. Последствия ручного изменения места для броней — отмена своей брони
/// при «Занял», вытеснение чужого закрепления, завершение назначенной брони — добавляются в тикете 06.
/// </summary>
internal sealed class SpotChangeCoordinator(
    IHistoryRecorder history,
    IBookingSpotChangeRules spotChangeRules,
    IMapUpdatePublisher map) : ISpotChangeCoordinator
{
    private const string MapSignalKey = "map-updated";

    /// <inheritdoc />
    public async Task<SpotChangeResult> ApplyManualAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        ActorState actor,
        SpotDecision decision,
        OccupancyEvent occupancyEvent,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(occupancyEvent);

        var spot = snapshot.FindSpot(decision.SpotId)
            ?? throw new InvalidOperationException($"Места {decision.SpotId} нет в снимке парковки.");
        var previous = spot.Status;
        var action = decision.Outcome switch
        {
            SpotRuleOutcome.Occupy => Occupy(spot, actor.User, scope.Now),
            SpotRuleOutcome.Release => Release(spot, actor.User, scope.Now),
            var outcome => throw new InvalidOperationException($"Решение {outcome} не меняет место вручную.")
        };

        var historyId = await history.RecordOccupancyAsync(
            scope, snapshot.Parking.Id, action, spot, previous, occupancyEvent, ct);
        PublishAfterCommit(scope, snapshot.Parking.Id, spot.Id);
        return new SpotChangeResult(historyId, [spot.Id]);
    }

    /// <inheritdoc />
    public void ReleaseHold(ScenarioScope scope, ParkingSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);

        var noneDisplaced = new HashSet<Guid>();
        var plan = spotChangeRules.Rebalance(
            snapshot.BookingState(scope.Now), noneDisplaced, RebalanceTrigger.HoldReleased, scope.Now);
        foreach (var decision in plan)
        {
            if (decision.Outcome != BookingRuleOutcome.Rehold)
                throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у повода HoldReleased.");

            var booking = snapshot.FindBooking(decision.BookingId!.Value)
                ?? throw new InvalidOperationException($"Брони {decision.BookingId} нет в снимке парковки.");
            booking.HoldSpot(decision.SpotId!.Value);
        }
    }

    private static HistoryActionType Occupy(ParkingSpot spot, User user, DateTimeOffset now)
    {
        spot.Occupy(user.Id, now, user.Tags);
        return HistoryActionType.SpotOccupied;
    }

    private static HistoryActionType Release(ParkingSpot spot, User user, DateTimeOffset now)
    {
        spot.Release(user.Id, now);
        return HistoryActionType.SpotReleased;
    }

    /// <summary>Отмечает место изменённым и регистрирует один сигнал карты на сценарий со всеми изменёнными местами.</summary>
    private void PublishAfterCommit(ScenarioScope scope, Guid parkingId, Guid spotId)
    {
        scope.AddChangedSpot(spotId);
        scope.AfterCommitOnce(MapSignalKey, ct => map.PublishAsync(parkingId, scope.ChangedSpotIds.ToArray(), ct));
    }
}
