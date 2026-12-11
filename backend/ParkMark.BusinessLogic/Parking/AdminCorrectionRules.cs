using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Реализует <see cref="IAdminSpotRules"/> — фасад действий администратора. Проверяет согласованность фактов, причину
/// и соответствие вида действия методу, затем передаёт вызов: доступность места — <see cref="AdminAvailabilityRules"/>,
/// освобождение, назначение и «Освободить все» — <see cref="AdminOccupancyRules"/>.
/// </summary>
internal sealed class AdminCorrectionRules(AdminAvailabilityRules availability, AdminOccupancyRules occupancy)
    : IAdminSpotRules
{
    /// <inheritdoc />
    public AdminCorrectionDecision PlanAvailability(AdminAction action, SpotFacts spot) =>
        Validate(action, spot, AdminActionKind.Close, AdminActionKind.Reopen)
        ?? availability.Plan(action, spot);

    /// <inheritdoc />
    public AdminCorrectionDecision PlanRelease(AdminAction action, SpotFacts spot) =>
        Validate(action, spot, AdminActionKind.Release, AdminActionKind.ReleaseWithoutAsking)
        ?? occupancy.PlanRelease(action, spot);

    /// <inheritdoc />
    public AdminCorrectionDecision PlanAssign(AdminAction action, SpotFacts spot, ActorState assignee)
    {
        ArgumentNullException.ThrowIfNull(assignee);

        return Validate(action, spot, AdminActionKind.Assign) ?? occupancy.PlanAssign(action, spot, assignee);
    }

    /// <inheritdoc />
    public AdminCorrectionDecision PlanReleaseAll(Guid parkingId, string? reason, IReadOnlyList<SpotFacts> spots)
    {
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(parkingId));
        ArgumentNullException.ThrowIfNull(spots);

        return string.IsNullOrWhiteSpace(reason)
            ? AdminCorrectionDecision.Denied([], null, SpotRuleDenial.InvalidAction)
            : occupancy.PlanReleaseAll(parkingId, reason, spots);
    }

    /// <summary>
    /// Отказ «недопустимое действие», если нет причины или вид действия не из <paramref name="allowed"/>; иначе
    /// <c>null</c>. Действие над другим местом — несогласованные факты.
    /// </summary>
    private static AdminCorrectionDecision? Validate(AdminAction action, SpotFacts spot, params AdminActionKind[] allowed)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(spot);
        if (action.SpotId != spot.Spot.Id)
            throw new ArgumentException("Действие администратора относится к другому месту.", nameof(action));

        // Причину без текста не пропускает AdminAction.Create; проверка — на случай сущности, прочитанной из хранилища.
        var reason = string.IsNullOrWhiteSpace(action.Reason) ? null : action.Reason;
        var valid = reason is not null && allowed.Contains(action.Action);
        return valid ? null : AdminCorrectionDecision.Denied([spot.Spot.Id], reason, SpotRuleDenial.InvalidAction);
    }
}
