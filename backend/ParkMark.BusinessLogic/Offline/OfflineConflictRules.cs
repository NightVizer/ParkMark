using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;

namespace ParkMark.BusinessLogic.Offline;

/// <summary>
/// Перепроверка и закрытие открытого конфликта. Конфликт другого парковочного дня автоматически не применяется и
/// остаётся администратору; запрет, несовпадение или ожидание ответа владельца оставляют конфликт открытым. Причина
/// ручного разрешения обязательна.
/// </summary>
internal sealed class OfflineConflictRules(OccupancyQuestionRules questions)
{
    /// <summary>Конфликт открыт и зарегистрирован в текущий парковочный день: его можно перепроверить.</summary>
    public bool CanRetry(OfflineConflictFacts conflict, DateOnly today) =>
        conflict.IsOpen && conflict.RegisteredDay == today;

    /// <summary>
    /// Владелец занятия ещё не ответил на вопрос, поэтому конфликт ждёт его ответа (решение пользователя 2026-12-07):
    /// место «под вопросом» ночной проверки или <paramref name="openQuestion"/> ещё актуален — то же занятие той же
    /// версии, как его проверяет ответ владельца.
    /// </summary>
    public bool AwaitsOwnerAnswer(SpotFacts current, OccupancyQuestion? openQuestion) =>
        current.Spot.Status == SpotStatus.Questioned
        || (openQuestion is not null
            && questions.Check(current, openQuestion, openQuestion.OwnerId, openQuestion.Kind) == QuestionCheck.Valid);

    /// <summary>
    /// Разрешает конфликт автоматически только при правах и допустимом текущем действии; иначе конфликт остаётся
    /// открытым. <paramref name="spot"/> — <c>null</c>, если место не проверялось.
    /// </summary>
    public OfflineActionDecision DecideRecheck(OfflineConflictFacts conflict, bool permitted, SpotDecision? spot) =>
        permitted && spot is not null && spot.Outcome != SpotRuleOutcome.Denied
            ? OfflineActionDecision.ResolveAutomatically(conflict.ConflictHistoryId, spot)
            : OfflineActionDecision.KeepOpen(conflict.ConflictHistoryId, spot);

    /// <summary>
    /// Сверяет исправление с местом и парковкой конфликта, затем закрывает открытый конфликт решением администратора.
    /// Закрытый конфликт — отказ «уже разрешён», пустая причина — отказ «нет причины».
    /// </summary>
    public OfflineActionDecision Resolve(OfflineConflictFacts conflict, AppliedSpotCorrection? correction, string? reason)
    {
        if (correction is not null
            && (correction.ParkingId != conflict.ParkingId || correction.SpotId != conflict.Action.SpotId))
            throw new ArgumentException("Исправление относится к другому месту или парковке.", nameof(correction));

        if (!conflict.IsOpen)
            return OfflineActionDecision.ResolutionDenied(conflict.ConflictHistoryId, OfflineRuleDenial.AlreadyResolved);
        if (string.IsNullOrWhiteSpace(reason))
            return OfflineActionDecision.ResolutionDenied(conflict.ConflictHistoryId, OfflineRuleDenial.MissingReason);

        return OfflineActionDecision.ResolveByAdmin(conflict.ConflictHistoryId, reason, correction?.CorrectionHistoryId);
    }
}
