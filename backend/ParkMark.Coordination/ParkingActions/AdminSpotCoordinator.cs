using Microsoft.Extensions.Options;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.Scenarios;
using ParkMark.Coordination.SpotChanges;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.ParkingActions;

/// <summary>
/// Действия администратора над местом одним путём: блокировка парковки (её берёт исполнитель), проверка роли и
/// причины, снимок, план правил администратора и согласование изменения места. Повтор вопроса владельцу при открытом
/// вопросе о том же занятии возвращает прежний вопрос.
/// </summary>
internal sealed class AdminSpotCoordinator(
    ScenarioRunner runner,
    ParkingSnapshotReader snapshots,
    IUserRepository users,
    AccessGuard guard,
    IAdminSpotRules rules,
    OccupancyQuestionStore questions,
    ISpotChangeCoordinator spotChanges,
    SpotViews spotViews,
    IOptions<CoordinationOptions> options) : IAdminSpotCoordinator
{
    /// <inheritdoc />
    public Task<ScenarioResult<AdminSpotActionView>> CloseSpotAsync(
        Guid adminId,
        Guid spotId,
        string reason,
        CancellationToken ct) =>
        RunAdminAsync("admin-spot.close", adminId, spotId, AdminActionKind.Close, reason, targetUserId: null, ct);

    /// <inheritdoc />
    public Task<ScenarioResult<AdminSpotActionView>> ReopenSpotAsync(
        Guid adminId,
        Guid spotId,
        string reason,
        CancellationToken ct) =>
        RunAdminAsync("admin-spot.reopen", adminId, spotId, AdminActionKind.Reopen, reason, targetUserId: null, ct);

    /// <inheritdoc />
    public Task<ScenarioResult<AdminSpotActionView>> ReleaseSpotAsync(
        Guid adminId,
        Guid spotId,
        string reason,
        bool doNotAskOwner,
        CancellationToken ct) =>
        RunAdminAsync(
            "admin-spot.release",
            adminId,
            spotId,
            doNotAskOwner ? AdminActionKind.ReleaseWithoutAsking : AdminActionKind.Release,
            reason,
            targetUserId: null,
            ct);

    /// <inheritdoc />
    public Task<ScenarioResult<AdminSpotActionView>> AssignSpotAsync(
        Guid adminId,
        Guid spotId,
        Guid? targetUserId,
        string reason,
        CancellationToken ct) =>
        RunAdminAsync("admin-spot.assign", adminId, spotId, AdminActionKind.Assign, reason, targetUserId, ct);

    /// <inheritdoc />
    public Task<ScenarioResult<ReleaseAllView>> ReleaseAllAsync(Guid adminId, string reason, CancellationToken ct) =>
        runner.RunAsync<ReleaseAllView>("admin-spot.release-all", async (scope, token) =>
        {
            var admin = await guard.FindAdminAsync(adminId, token);
            if (admin is null)
                return ScenarioResult<ReleaseAllView>.Fail(CoordinationErrorCodes.Forbidden);
            if (string.IsNullOrWhiteSpace(reason))
                return ScenarioResult<ReleaseAllView>.Fail(CoordinationErrorCodes.ValidationFailed);

            var snapshot = await snapshots.ReadForChangeAsync(token);
            var decision = rules.PlanReleaseAll(options.Value.ParkingId, reason, snapshot.AllFacts());
            if (decision.Outcome != AdminCorrectionOutcome.ReleaseAll)
                return ScenarioResult<ReleaseAllView>.Fail(CoordinationErrorCodes.ValidationFailed);

            await spotChanges.ApplyAdminAsync(scope, snapshot, admin, actionId: null, decision, assignee: null, token);
            return ScenarioResult<ReleaseAllView>.Ok(new ReleaseAllView(decision.SpotIds.Count));
        }, ct);

    private Task<ScenarioResult<AdminSpotActionView>> RunAdminAsync(
        string operation,
        Guid adminId,
        Guid spotId,
        AdminActionKind kind,
        string reason,
        Guid? targetUserId,
        CancellationToken ct) =>
        runner.RunAsync<AdminSpotActionView>(operation, async (scope, token) =>
        {
            var admin = await guard.FindAdminAsync(adminId, token);
            if (admin is null)
                return Fail(CoordinationErrorCodes.Forbidden);
            if (string.IsNullOrWhiteSpace(reason))
                return Fail(CoordinationErrorCodes.ValidationFailed);

            var snapshot = await snapshots.ReadForChangeAsync(token);
            var spot = snapshot.FindSpot(spotId);
            if (spot is null)
                return Fail(CoordinationErrorCodes.SpotNotFound);

            User? assignee = null;
            if (kind == AdminActionKind.Assign)
            {
                assignee = await users.GetByIdAsync(targetUserId ?? admin.Id, token);
                if (assignee is null)
                    return Fail(CoordinationErrorCodes.UserNotFound);
            }

            var action = AdminAction.Create(admin.Id, spot.Id, kind, reason);
            var decision = Plan(action, snapshot.Facts(spot), assignee is null ? null : snapshot.Actor(assignee));
            switch (decision.Outcome)
            {
                case AdminCorrectionOutcome.Denied:
                    return Fail(SpotDenialCodes.ForAdmin(decision.Denial!.Value));
                case AdminCorrectionOutcome.NoChange:
                    return Fail(CoordinationErrorCodes.TransitionNotAllowed);
            }

            if (decision.Outcome == AdminCorrectionOutcome.AskOwner
                && await FindSameQuestionAsync(spot, token) is { } asked)
                return await ViewAsync(snapshot, spot, admin, asked.HistoryId, ownerNotified: true, token);

            var change = await spotChanges.ApplyAdminAsync(scope, snapshot, admin, action.Id, decision, assignee, token);
            var historyId = change.HistoryId
                ?? throw new InvalidOperationException($"Действие администратора {kind} не записано в историю.");
            return await ViewAsync(
                snapshot, spot, admin, historyId, decision.Outcome == AdminCorrectionOutcome.AskOwner, token);
        }, ct);

    /// <summary>Выбирает правило администратора по виду действия.</summary>
    private AdminCorrectionDecision Plan(AdminAction action, SpotFacts facts, BusinessLogic.Access.ActorState? assignee) =>
        action.Action switch
        {
            AdminActionKind.Close or AdminActionKind.Reopen => rules.PlanAvailability(action, facts),
            AdminActionKind.Release or AdminActionKind.ReleaseWithoutAsking => rules.PlanRelease(action, facts),
            AdminActionKind.Assign => rules.PlanAssign(
                action, facts, assignee ?? throw new InvalidOperationException("Назначению нужен получатель.")),
            var kind => throw new InvalidOperationException($"Вид действия {kind} не бывает у действия над местом.")
        };

    /// <summary>
    /// Открытый вопрос администратора о текущем занятии места или <see langword="null"/>. Вопрос о другом занятии
    /// устарел: его закрывает согласование изменения места, и вопрос задаётся заново.
    /// </summary>
    private async Task<AdminQuestion?> FindSameQuestionAsync(ParkingSpot spot, CancellationToken ct)
    {
        var open = await questions.FindOpenAdminAsync(spot.Id, ct);
        return open is not null && open.IsAbout(ParkingSnapshot.OccupantOf(spot), spot.OccupiedAt) ? open : null;
    }

    private async Task<ScenarioResult<AdminSpotActionView>> ViewAsync(
        ParkingSnapshot snapshot,
        ParkingSpot spot,
        User admin,
        Guid historyId,
        bool ownerNotified,
        CancellationToken ct)
    {
        var occupants = await spotViews.ReadOccupantsAsync([spot], ct);
        return ScenarioResult<AdminSpotActionView>.Ok(
            new AdminSpotActionView(spotViews.ToView(snapshot, spot, admin, occupants), historyId, ownerNotified));
    }

    private static ScenarioResult<AdminSpotActionView> Fail(string code) =>
        ScenarioResult<AdminSpotActionView>.Fail(code);
}
