using ParkMark.BusinessLogic.Offline;
using ParkMark.Coordination.History;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Offline;

/// <summary>
/// Приём очереди офлайн-действий: по одному действию за сценарий в порядке очереди. Каждое — блокировка парковки (её
/// берёт исполнитель), снимок, повтор по идентификатору клиентского события, правило первого получения и применение
/// исхода: принятое — как онлайн «Занял» или «Освободить», конфликт — запись истории и уведомления администраторам.
/// </summary>
internal sealed class OfflineSyncCoordinator(
    ScenarioRunner runner,
    ParkingSnapshotReader snapshots,
    IOccupancyEventRepository events,
    IUserRepository users,
    AccessGuard guard,
    IOfflineActionRules offlineRules,
    ISpotChangeCoordinator spotChanges,
    IHistoryRecorder history,
    INotificationOutbox notifications,
    TimeProvider time) : IOfflineSyncCoordinator
{
    /// <inheritdoc />
    public async Task<ScenarioResult<OfflineSyncView>> SubmitAsync(
        Guid userId,
        IReadOnlyList<OfflineEventCommand> events,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(events);

        if (await users.GetByIdAsync(userId, ct) is null)
            return ScenarioResult<OfflineSyncView>.Fail(CoordinationErrorCodes.Unauthenticated);

        var results = new List<OfflineEventResultView>(events.Count);
        foreach (var command in events.OrderBy(command => command.Sequence))
        {
            var result = await runner.RunAsync<OfflineEventResultView>(
                "offline.event", (scope, token) => ProcessAsync(scope, userId, command, token), ct);
            results.Add(result.Data
                ?? throw new InvalidOperationException($"Офлайн-действие {command.ClientEventId} не получило исхода."));
        }

        return ScenarioResult<OfflineSyncView>.Ok(new OfflineSyncView(results, time.GetUtcNow()));
    }

    /// <summary>
    /// Одно офлайн-действие в своей транзакции. Исход всегда успешный: отклонение — тоже исход действия, а не отказ
    /// сценария.
    /// </summary>
    private async Task<ScenarioResult<OfflineEventResultView>> ProcessAsync(
        ScenarioScope scope,
        Guid userId,
        OfflineEventCommand command,
        CancellationToken ct)
    {
        if (command.ClientEventId == Guid.Empty || !Enum.IsDefined(command.Action))
            return Outcome(command, SyncResult.Rejected, CoordinationErrorCodes.ValidationFailed);

        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            // Пользователя удалили во время приёма: действие без прав, а сохранить его без пользователя не даёт внешний
            // ключ, поэтому отметка не сохраняется.
            return Outcome(command, SyncResult.Rejected, CoordinationErrorCodes.Forbidden);

        var snapshot = await snapshots.ReadForChangeAsync(scope, ct);
        var stored = await events.GetByClientEventIdAsync(command.ClientEventId, ct);
        if (stored is not null)
            return Repeat(stored, userId, command);

        var spot = snapshot.FindSpot(command.SpotId);
        var actor = snapshot.Actor(user);
        var occupancyEvent = new OccupancyEvent(
            user.Id,
            command.SpotId,
            command.Action,
            OccupancySource.Offline,
            command.ClientEventId,
            command.DeviceCreatedAt,
            scope.Now);
        var decision = offlineRules.Receive(
            occupancyEvent, actor, spot is null ? null : snapshot.Facts(spot), guard.IsPermitted(user));

        switch (decision.Outcome)
        {
            case OfflineRuleOutcome.Apply:
                occupancyEvent.RecordFirstResult(SyncResult.Accepted, scope.Now);
                await events.AddAsync(occupancyEvent, ct);
                await spotChanges.ApplyManualAsync(scope, snapshot, actor, decision.Spot!, occupancyEvent, ct);
                return Outcome(command, SyncResult.Accepted, null);

            case OfflineRuleOutcome.OpenConflict:
                var reasonCode = SpotDenialCodes.ForManual(decision.Spot!.Denial!.Value, spot!);
                occupancyEvent.RecordFirstResult(SyncResult.Conflict, scope.Now, reasonCode);
                await events.AddAsync(occupancyEvent, ct);
                var historyId = await history.RecordConflictDetectedAsync(
                    scope, snapshot.Parking.Id, spot!, occupancyEvent, ct);
                await notifications.AddForConflictAsync(
                    scope, decision, EventKeys.ConflictDetected(occupancyEvent.Id), historyId, ct);
                return Outcome(command, SyncResult.Conflict, reasonCode);

            case OfflineRuleOutcome.Denied when decision.Denial == OfflineRuleDenial.NotPermitted:
                occupancyEvent.RecordFirstResult(SyncResult.Rejected, scope.Now, CoordinationErrorCodes.Forbidden);
                await events.AddAsync(occupancyEvent, ct);
                return Outcome(command, SyncResult.Rejected, CoordinationErrorCodes.Forbidden);

            case OfflineRuleOutcome.Denied when decision.Denial == OfflineRuleDenial.SpotNotFound:
                // Внешний ключ на место не даёт сохранить действие о несуществующем месте: повтор оценивается заново.
                return Outcome(command, SyncResult.Rejected, CoordinationErrorCodes.SpotNotFound);

            default:
                throw new InvalidOperationException(
                    $"Решение {decision.Outcome} {decision.Denial} не бывает при первом получении офлайн-действия.");
        }
    }

    /// <summary>
    /// Повтор действия: тот же пользователь, место и действие получают первый исход с кодом причины, ничего не
    /// применяется. Идентификатор чужого действия — отклонено с <c>validation_failed</c>.
    /// </summary>
    private static ScenarioResult<OfflineEventResultView> Repeat(
        OccupancyEvent stored,
        Guid userId,
        OfflineEventCommand command)
    {
        if (!ClientEventRepeat.IsSameAction(stored, userId, command.SpotId, command.Action))
            return Outcome(command, SyncResult.Rejected, CoordinationErrorCodes.ValidationFailed);

        var result = stored.SyncResult
            ?? throw new InvalidOperationException($"У сохранённого действия {stored.Id} нет первого результата.");
        return Outcome(command, result, stored.ReasonCode);
    }

    private static ScenarioResult<OfflineEventResultView> Outcome(
        OfflineEventCommand command,
        SyncResult result,
        string? reasonCode) =>
        ScenarioResult<OfflineEventResultView>.Ok(new OfflineEventResultView(command.ClientEventId, result, reasonCode));
}
