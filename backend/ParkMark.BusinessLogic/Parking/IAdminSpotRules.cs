using ParkMark.BusinessLogic.Access;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Внешний контракт действий администратора с местом. Причина обязательна для всех действий; без неё, при виде
/// действия, не подходящем методу, или при недопустимом переходе — отказ <see cref="SpotRuleDenial.InvalidAction"/>.
/// <see cref="AdminAction"/> над другим местом, чем <see cref="SpotFacts.Spot"/>, — несогласованные факты:
/// <see cref="ArgumentException"/>. Ответ владельца на вопрос администратора — <see cref="IOccupancyReplyRules"/>.
/// </summary>
public interface IAdminSpotRules
{
    /// <summary>
    /// Закрытие (<see cref="Models.AdminActionKind.Close"/>) открытого места и открытие
    /// (<see cref="Models.AdminActionKind.Reopen"/>) закрытого. Занятое место закрывается без освобождения.
    /// Закрытие снимает скрытое закрепление брони на месте.
    /// </summary>
    AdminCorrectionDecision PlanAvailability(AdminAction action, SpotFacts spot);

    /// <summary>
    /// Освобождение занятого места (в том числе «под вопросом»): <see cref="Models.AdminActionKind.Release"/> — вопрос
    /// владельцу, место остаётся занятым до ответа; <see cref="Models.AdminActionKind.ReleaseWithoutAsking"/> —
    /// освобождение без вопроса.
    /// </summary>
    AdminCorrectionDecision PlanRelease(AdminAction action, SpotFacts spot);

    /// <summary>
    /// Назначение места сотруднику или себе (<see cref="Models.AdminActionKind.Assign"/>). Как ручное «Занял»:
    /// отказ «уже занимает место», если получатель занимает место; затем «недоступно», если место не входит во
    /// вместимость; затем «нет метки». Действующая бронь получателя назначению не мешает и отменяется; чужое
    /// закрепление на месте вытесняется.
    /// </summary>
    AdminCorrectionDecision PlanAssign(AdminAction action, SpotFacts spot, ActorState assignee);

    /// <summary>
    /// «Освободить все»: снимает занятия со всех занятых мест (в том числе «под вопросом») парковки
    /// <paramref name="parkingId"/>; места других парковок не трогает. Брони не отменяет, называет каждого, чьё
    /// занятие снято, и назначенные брони снятых мест.
    /// </summary>
    AdminCorrectionDecision PlanReleaseAll(Guid parkingId, string? reason, IReadOnlyList<SpotFacts> spots);
}
