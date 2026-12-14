using Microsoft.Extensions.Options;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.History;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;
using ParkMark.DataAccess;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Offline;

/// <summary>
/// Разбор офлайн-конфликтов администратором: список без транзакции и решение по конфликту одним сценарием —
/// блокировка парковки (её берёт исполнитель), проверка роли, конфликт и его открытость, исправление места через план
/// администратора (<see cref="AdminCorrectionPlan"/>) и согласование изменения места, затем правило закрытия конфликта.
/// </summary>
internal sealed class ConflictAdminCoordinator(
    ScenarioRunner runner,
    ParkingSnapshotReader snapshots,
    AccessGuard guard,
    IOfflineActionRules offlineRules,
    IAdminSpotRules adminRules,
    OfflineConflictReader conflicts,
    OccupancyQuestionStore questions,
    ISpotChangeCoordinator spotChanges,
    IHistoryRecorder history,
    INotificationOutbox notifications,
    IOptions<CoordinationOptions> options) : IConflictAdminCoordinator
{
    /// <inheritdoc />
    public async Task<ScenarioResult<PageView<ConflictView>>> ListConflictsAsync(
        Guid adminId,
        ConflictQuery query,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (await guard.FindAdminAsync(adminId, ct) is null)
            return ScenarioResult<PageView<ConflictView>>.Fail(CoordinationErrorCodes.Forbidden);

        var limit = query.Limit ?? options.Value.DefaultPageLimit;
        if (limit < 1)
            return ScenarioResult<PageView<ConflictView>>.Fail(CoordinationErrorCodes.ValidationFailed);

        var open = query.State switch
        {
            ConflictState.Open => true,
            ConflictState.Resolved => false,
            _ => (bool?)null
        };
        RepositoryPage<ConflictRecord> page;
        try
        {
            page = await conflicts.ListAsync(open, query.Cursor, Math.Min(limit, options.Value.MaxPageLimit), ct);
        }
        catch (ArgumentException e) when (e.ParamName == "cursor")
        {
            return ScenarioResult<PageView<ConflictView>>.Fail(CoordinationErrorCodes.ValidationFailed);
        }

        var snapshot = await snapshots.ReadAsync(ct);
        return ScenarioResult<PageView<ConflictView>>.Ok(new PageView<ConflictView>(
            page.Items.Select(record => ToView(record, snapshot)).ToArray(),
            page.NextCursor));
    }

    /// <inheritdoc />
    public Task<ScenarioResult<ConflictView>> ResolveConflictAsync(
        Guid adminId,
        Guid historyId,
        ResolveConflictCommand command,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        return runner.RunAsync<ConflictView>("conflict.resolve", async (scope, token) =>
        {
            var admin = await guard.FindAdminAsync(adminId, token);
            if (admin is null)
                return Fail(CoordinationErrorCodes.Forbidden);

            var snapshot = await snapshots.ReadForChangeAsync(token);
            var record = await conflicts.GetAsync(historyId, token);
            if (record is null)
                return Fail(CoordinationErrorCodes.ConflictNotFound);

            var conflict = conflicts.Facts(record, snapshot.Parking);
            if (!conflict.IsOpen)
                return Fail(CoordinationErrorCodes.ConflictAlreadyResolved);
            if (string.IsNullOrWhiteSpace(command.Reason))
                return Fail(CoordinationErrorCodes.ValidationFailed);

            var spot = snapshot.FindSpot(record.Event.SpotId)
                ?? throw new InvalidOperationException($"Места {record.Event.SpotId} конфликта {historyId} нет в снимке.");
            var previous = spot.Status;
            AppliedSpotCorrection? correction = null;
            if (command.Correction is { } kind)
            {
                // Исправление меняет место, но этот же конфликт администратор закрывает сам.
                scope.SuppressRecheck(historyId);
                var (correctionHistoryId, denial) = await ApplyCorrectionAsync(
                    scope, snapshot, admin, record, spot, kind, command.Reason, token);
                if (denial is not null)
                    return Fail(denial);
                correction = new AppliedSpotCorrection(
                    snapshot.Parking.Id, spot.Id, correctionHistoryId!.Value, command.Reason);
            }

            var decision = offlineRules.ResolveByAdmin(conflict, correction, command.Reason);
            switch (decision.Outcome)
            {
                case OfflineRuleOutcome.ResolveByAdmin:
                    break;
                case OfflineRuleOutcome.Denied when decision.Denial == OfflineRuleDenial.AlreadyResolved:
                    return Fail(CoordinationErrorCodes.ConflictAlreadyResolved);
                case OfflineRuleOutcome.Denied when decision.Denial == OfflineRuleDenial.MissingReason:
                    return Fail(CoordinationErrorCodes.ValidationFailed);
                default:
                    throw new InvalidOperationException(
                        $"Решение {decision.Outcome} {decision.Denial} не бывает у решения администратора по конфликту.");
            }

            var resolutionId = await history.RecordConflictResolvedAsync(
                scope,
                snapshot.Parking.Id,
                new ConflictResolutionEvent(
                    spot,
                    previous,
                    record.Event,
                    historyId,
                    admin.Id,
                    decision.Reason,
                    decision.CorrectionHistoryId),
                token) ?? throw new InvalidOperationException($"Решение по конфликту {historyId} не записано в историю.");
            await notifications.AddForConflictAsync(
                scope, decision, EventKeys.ConflictResolved(historyId), resolutionId, token);

            var resolution = new ConflictResolutionView(
                resolutionId, scope.Now, UserNames.Summary(admin), decision.Reason, decision.CorrectionHistoryId);
            return ScenarioResult<ConflictView>.Ok(ToView(record, snapshot) with { Resolved = true, Resolution = resolution });
        }, ct);
    }

    /// <summary>
    /// Исправление места при разборе конфликта — действие администратора над местом конфликта по общему плану;
    /// «Назначить» отдаёт место автору конфликта. Возвращает запись истории исправления или код отказа: недопустимое
    /// исправление — <c>transition_not_allowed</c> или <c>spot_not_allowed</c>. Вопрос владельцу при уже открытом
    /// вопросе о том же занятии не задаётся заново: исправлением служит прежний вопрос.
    /// </summary>
    private async Task<(Guid? CorrectionHistoryId, string? Denial)> ApplyCorrectionAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User admin,
        ConflictRecord record,
        ParkingSpot spot,
        AdminActionKind kind,
        string reason,
        CancellationToken ct)
    {
        User? assignee = null;
        if (kind == AdminActionKind.Assign)
        {
            assignee = record.Author;
            if (assignee is null)
                return (null, CoordinationErrorCodes.UserNotFound);
        }

        var action = AdminAction.Create(admin.Id, spot.Id, kind, reason);
        var plan = AdminCorrectionPlan.Plan(
            adminRules, action, snapshot.Facts(spot), assignee is null ? null : snapshot.Actor(assignee));
        switch (plan.Outcome)
        {
            case AdminCorrectionOutcome.Denied:
                return (null, SpotDenialCodes.ForAdmin(plan.Denial!.Value));
            case AdminCorrectionOutcome.NoChange:
                return (null, CoordinationErrorCodes.TransitionNotAllowed);
        }

        if (plan.Outcome == AdminCorrectionOutcome.AskOwner
            && await questions.FindOpenAboutCurrentAsync(spot, ct) is { } asked)
            return (asked.HistoryId, null);

        var change = await spotChanges.ApplyAdminAsync(scope, snapshot, admin, action.Id, plan, assignee, ct);
        return (change.HistoryId
            ?? throw new InvalidOperationException($"Исправление места {kind} не записано в историю."), null);
    }

    private static ConflictView ToView(ConflictRecord record, ParkingSnapshot snapshot)
    {
        var spot = snapshot.FindSpot(record.Event.SpotId)
            ?? throw new InvalidOperationException($"Места {record.Event.SpotId} конфликта {record.Entry.Id} нет в снимке.");
        var resolution = record.Resolution is { } entry
            ? new ConflictResolutionView(
                entry.Id,
                entry.CreatedAt,
                record.ResolvedBy is null ? null : UserNames.Summary(record.ResolvedBy),
                entry.OccupancyDetails?.ResolutionReason,
                entry.OccupancyDetails?.CorrectionHistoryId)
            : null;
        return new ConflictView(
            record.Entry.Id,
            record.Entry.CreatedAt,
            record.Event.Status,
            record.Event.ReasonCode,
            snapshot.RefOf(spot),
            record.Author is null ? null : UserNames.Summary(record.Author),
            resolution is not null,
            resolution);
    }

    private static ScenarioResult<ConflictView> Fail(string code) => ScenarioResult<ConflictView>.Fail(code);
}
