using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.ParkingActions;

/// <summary>
/// «Занял» и «Освободить» одним путём: блокировка парковки (её берёт исполнитель), снимок, повтор по идентификатору
/// клиентского события, правило ручного действия, сохранённая отметка с первым результатом и согласование изменения
/// места. Ответы владельца на ночной вопрос и на вопрос администратора — тем же исполнителем: открытый вопрос места,
/// правило ответа и согласование изменения места.
/// </summary>
internal sealed class OccupancyCoordinator(
    ScenarioRunner runner,
    IUserRepository users,
    ParkingSnapshotReader snapshots,
    IOccupancyEventRepository events,
    IManualSpotRules manual,
    IOccupancyReplyRules replies,
    OccupancyQuestionStore questions,
    ISpotChangeCoordinator spotChanges) : IOccupancyCoordinator
{
    /// <inheritdoc />
    public Task<ScenarioResult<OccupancyResultView>> OccupyAsync(
        Guid userId,
        Guid spotId,
        ManualActionCommand command,
        CancellationToken ct) =>
        RunManualAsync("occupancy.occupy", userId, spotId, command, OccupancyStatus.Occupy, ct);

    /// <inheritdoc />
    public Task<ScenarioResult<OccupancyResultView>> ReleaseAsync(
        Guid userId,
        Guid spotId,
        ManualActionCommand command,
        CancellationToken ct) =>
        RunManualAsync("occupancy.release", userId, spotId, command, OccupancyStatus.Release, ct);

    /// <inheritdoc />
    public Task<ScenarioResult<OccupancyResultView>> AnswerNightCheckAsync(
        Guid userId,
        Guid spotId,
        bool stillHere,
        CancellationToken ct) =>
        runner.RunAsync<OccupancyResultView>("occupancy.night-answer", async (scope, token) =>
        {
            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return Fail(CoordinationErrorCodes.Unauthenticated);

            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var spot = snapshot.FindSpot(spotId);
            if (spot is null)
                return Fail(CoordinationErrorCodes.SpotNotFound);

            var question = questions.FindOpenNight(spot, snapshot.Parking);
            if (question is null)
                return Fail(CoordinationErrorCodes.NightCheckNotPending);

            var decision = replies.ResolveNightReply(snapshot.Facts(spot), question, user.Id, stillHere);
            switch (decision.Outcome)
            {
                case NightOccupancyOutcome.Confirm or NightOccupancyOutcome.Release:
                    await spotChanges.ApplyNightAsync(scope, snapshot, decision, token);
                    break;
                case NightOccupancyOutcome.Denied when decision.Denial == SpotRuleDenial.NotOwner:
                    return Fail(CoordinationErrorCodes.NotYourSpot);
                default:
                    // Занятие сменилось или вопрос не того вида: ответ устарел.
                    return Fail(CoordinationErrorCodes.NightCheckNotPending);
            }

            return ScenarioResult<OccupancyResultView>.Ok(
                new OccupancyResultView(SyncResult.Accepted, null, snapshot.RefOf(spot), scope.Now));
        }, ct);

    /// <inheritdoc />
    public Task<ScenarioResult<OccupancyResultView>> AnswerMoveRequestAsync(
        Guid userId,
        Guid spotId,
        bool willMove,
        CancellationToken ct) =>
        runner.RunAsync<OccupancyResultView>("occupancy.move-answer", async (scope, token) =>
        {
            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return Fail(CoordinationErrorCodes.Unauthenticated);

            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var spot = snapshot.FindSpot(spotId);
            if (spot is null)
                return Fail(CoordinationErrorCodes.SpotNotFound);

            var question = await questions.FindOpenAdminAsync(spot.Id, token);
            if (question is null)
                return Fail(CoordinationErrorCodes.MoveQuestionNotPending);

            var decision = replies.ResolveAdminReply(
                snapshot.Facts(spot), OccupancyQuestionStore.ToRuleQuestion(question), user.Id, willMove);
            switch (decision.Outcome)
            {
                case AdminCorrectionOutcome.Release or AdminCorrectionOutcome.OwnerDeclined:
                    await spotChanges.ApplyOwnerReplyAsync(scope, snapshot, user, question, decision, token);
                    break;
                case AdminCorrectionOutcome.Denied when decision.Denial == SpotRuleDenial.NotOwner:
                    return Fail(CoordinationErrorCodes.NotYourSpot);
                default:
                    // Занятие сменилось или вопрос не того вида: ответ устарел.
                    return Fail(CoordinationErrorCodes.MoveQuestionNotPending);
            }

            return ScenarioResult<OccupancyResultView>.Ok(
                new OccupancyResultView(SyncResult.Accepted, null, snapshot.RefOf(spot), scope.Now));
        }, ct);

    private Task<ScenarioResult<OccupancyResultView>> RunManualAsync(
        string operation,
        Guid userId,
        Guid spotId,
        ManualActionCommand command,
        OccupancyStatus action,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        return runner.RunAsync<OccupancyResultView>(operation, async (scope, token) =>
        {
            if (command.ClientEventId == Guid.Empty)
                return Fail(CoordinationErrorCodes.ValidationFailed);

            var user = await users.GetByIdAsync(userId, token);
            if (user is null)
                return Fail(CoordinationErrorCodes.Unauthenticated);

            var snapshot = await snapshots.ReadForChangeAsync(scope, token);
            var stored = await events.GetByClientEventIdAsync(command.ClientEventId, token);
            if (stored is not null)
                return Repeat(stored, userId, spotId, action, snapshot, scope.Now);

            var spot = snapshot.FindSpot(spotId);
            if (spot is null)
                return Fail(CoordinationErrorCodes.SpotNotFound);

            var actor = snapshot.Actor(user);
            var facts = snapshot.Facts(spot);
            var decision = action == OccupancyStatus.Occupy
                ? manual.EvaluateOccupy(actor, facts)
                : manual.EvaluateRelease(user, facts);
            if (decision.Outcome == SpotRuleOutcome.Denied)
                return Fail(SpotDenialCodes.ForManual(decision.Denial!.Value, spot));

            var occupancyEvent = new OccupancyEvent(
                user.Id,
                spot.Id,
                action,
                OccupancySource.Online,
                command.ClientEventId,
                command.DeviceCreatedAt,
                scope.Now);
            occupancyEvent.RecordFirstResult(SyncResult.Accepted, scope.Now);
            await events.AddAsync(occupancyEvent, token);
            await spotChanges.ApplyManualAsync(scope, snapshot, actor, decision, occupancyEvent, token);

            return ScenarioResult<OccupancyResultView>.Ok(
                new OccupancyResultView(SyncResult.Accepted, null, snapshot.RefOf(spot), scope.Now));
        }, ct);
    }

    /// <summary>
    /// Повтор отметки: тот же пользователь, место и действие получают сохранённый первый результат с кодом причины и
    /// текущее место; ничего не записывается. Идентификатор чужой отметки — <c>validation_failed</c>.
    /// </summary>
    private static ScenarioResult<OccupancyResultView> Repeat(
        OccupancyEvent stored,
        Guid userId,
        Guid spotId,
        OccupancyStatus action,
        ParkingSnapshot snapshot,
        DateTimeOffset now)
    {
        if (!ClientEventRepeat.IsSameAction(stored, userId, spotId, action))
            return Fail(CoordinationErrorCodes.ValidationFailed);

        var spot = snapshot.FindSpot(spotId);
        if (spot is null)
            return Fail(CoordinationErrorCodes.SpotNotFound);

        var result = stored.SyncResult
            ?? throw new InvalidOperationException($"У сохранённой отметки {stored.Id} нет первого результата.");
        return ScenarioResult<OccupancyResultView>.Ok(
            new OccupancyResultView(result, stored.ReasonCode, snapshot.RefOf(spot), now));
    }

    private static ScenarioResult<OccupancyResultView> Fail(string code) =>
        ScenarioResult<OccupancyResultView>.Fail(code);
}
