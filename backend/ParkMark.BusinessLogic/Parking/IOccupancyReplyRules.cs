namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Внешний контракт ответов владельца занятия на вопросы; потребитель — ответы сотрудника (night-check и
/// move-answer). Отвечает владелец занятия, а не администратор и не задание полуночи. Проверки по порядку: вопрос
/// другого вида — отказ <see cref="SpotRuleDenial.WrongTarget"/>; отвечает не владелец из вопроса — отказ
/// <see cref="SpotRuleDenial.NotOwner"/>; занятие сменилось (другая версия, другой владелец, место не в ожидаемом
/// состоянии) — «без изменений». Вопрос о другом месте, чем <see cref="SpotFacts.Spot"/>, — несогласованные факты:
/// <see cref="ArgumentException"/>.
/// </summary>
public interface IOccupancyReplyRules
{
    /// <summary>
    /// Ответ на ночной вопрос: «ещё здесь» подтверждает занятие, «уехал» освобождает место. Ответ возможен и после
    /// смены даты, пока то же занятие «под вопросом». Назначенную бронь места решение не называет — как ручное
    /// «Освободить» (решение пользователя 2026-12-07).
    /// </summary>
    NightOccupancyDecision ResolveNightReply(SpotFacts spot, OccupancyQuestion request, Guid userId, bool stillHere);

    /// <summary>
    /// Ответ на вопрос администратора, переставит ли владелец машину: «уберу» сразу освобождает место
    /// (<see cref="AdminCorrectionOutcome.Release"/> с назначенной бронью места), «нет» сохраняет занятие
    /// (<see cref="AdminCorrectionOutcome.OwnerDeclined"/>). В обоих случаях задан
    /// <see cref="AdminCorrectionDecision.AdminReplyRecipientId"/>. Ответ возможен, пока то же занятие на месте,
    /// в том числе «под вопросом».
    /// </summary>
    AdminCorrectionDecision ResolveAdminReply(SpotFacts spot, OccupancyQuestion request, Guid userId, bool willMove);
}
