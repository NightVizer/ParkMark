using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Конфликт, который разрешается автоматически, и решение правил о нём.</summary>
/// <param name="Conflict">Открытый конфликт.</param>
/// <param name="Author">Автор действия конфликта на текущем снимке.</param>
/// <param name="Decision">Решение правил с исходом <see cref="OfflineRuleOutcome.ResolveAutomatically"/>.</param>
internal sealed record ConflictRecheck(OfflineConflictFacts Conflict, ActorState Author, OfflineActionDecision Decision);

/// <summary>
/// Перепроверка открытых офлайн-конфликтов изменённого места: только находит конфликт, который разрешается
/// автоматически; применяет разрешение согласование изменений места. Поэтому перепроверка от него не зависит.
/// </summary>
internal sealed class OfflineConflictRechecker(
    OfflineConflictReader conflicts,
    IUserRepository users,
    OccupancyQuestionStore questions,
    IOfflineActionRules rules,
    AccessGuard guard,
    ParkingCalendar calendar)
{
    /// <summary>
    /// Первый по времени регистрации открытый конфликт места за текущий парковочный день, который правила разрешают
    /// автоматически, или <see langword="null"/>. Место перепроверяется не больше одного раза за сценарий; конфликт,
    /// который администратор разбирает в этом же сценарии, пропускается. Остальные конфликты ждут следующего изменения
    /// места: проверка всех на одних фактах отдала бы одно место двоим.
    /// </summary>
    public async Task<ConflictRecheck?> FindResolvableAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        Guid spotId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);

        if (!scope.MarkRechecked(spotId) || snapshot.FindSpot(spotId) is not { } spot)
            return null;

        var today = calendar.LocalDay(snapshot.Parking, scope.Now);
        var open = await conflicts.GetOpenBySpotAsync(snapshot.Parking, spotId, today, ct);
        foreach (var conflict in open)
        {
            if (scope.IsRecheckSuppressed(conflict.ConflictHistoryId)
                || conflict.Action.UserId is not { } authorId
                || await users.GetByIdAsync(authorId, ct) is not { } author)
                continue;

            var actor = snapshot.Actor(author);
            var decision = rules.Recheck(
                conflict,
                actor,
                snapshot.Facts(spot),
                await OpenQuestionAsync(snapshot, spot, ct),
                guard.IsPermitted(author),
                today);
            if (decision.Outcome == OfflineRuleOutcome.ResolveAutomatically)
                return new ConflictRecheck(conflict, actor, decision);
        }

        return null;
    }

    /// <summary>Открытый вопрос владельцу занятия места: вопрос администратора, иначе ночной.</summary>
    private async Task<OccupancyQuestion?> OpenQuestionAsync(
        ParkingSnapshot snapshot,
        ParkingSpot spot,
        CancellationToken ct)
    {
        var admin = await questions.FindOpenAdminAsync(spot.Id, ct);
        return admin is not null
            ? OccupancyQuestionStore.ToRuleQuestion(admin)
            : questions.FindOpenNight(spot, snapshot.Parking);
    }
}
