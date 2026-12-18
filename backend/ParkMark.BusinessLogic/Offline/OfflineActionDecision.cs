using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;

namespace ParkMark.BusinessLogic.Offline;

/// <summary>Исход правила офлайн-действия.</summary>
public enum OfflineRuleOutcome
{
    /// <summary>Новое действие принято: его нужно применить к месту по <see cref="OfflineActionDecision.Spot"/>.</summary>
    Apply,

    /// <summary>Новое действие невыполнимо: нужно зарегистрировать конфликт, место не меняется.</summary>
    OpenConflict,

    /// <summary>Открытый конфликт остаётся открытым; место не меняется.</summary>
    KeepOpen,

    /// <summary>Конфликт разрешился сам: действие нужно применить к месту и записать разрешение конфликта.</summary>
    ResolveAutomatically,

    /// <summary>Конфликт закрыт решением администратора; исправление места, если было, уже применено.</summary>
    ResolveByAdmin,

    /// <summary>Действие или разрешение отклонено по правилам; причина — <see cref="OfflineActionDecision.Denial"/>.</summary>
    Denied
}

/// <summary>Причина отказа в офлайн-действии или в разрешении конфликта.</summary>
public enum OfflineRuleDenial
{
    /// <summary>У пользователя нет прав на действие.</summary>
    NotPermitted,

    /// <summary>Места события нет.</summary>
    SpotNotFound,

    /// <summary>Конфликт уже разрешён.</summary>
    AlreadyResolved,

    /// <summary>Не указана причина разрешения конфликта.</summary>
    MissingReason
}

/// <summary>
/// Решение об офлайн-действии или о конфликте. <see cref="FirstSyncResult"/> задан только для первого получения
/// действия; причину отказа правил места даёт <see cref="SpotDecision.Denial"/> в <see cref="Spot"/>.
/// </summary>
public sealed class OfflineActionDecision
{
    private OfflineActionDecision(
        OfflineRuleOutcome outcome,
        SyncResult? firstSyncResult,
        SpotDecision? spot,
        Guid? conflictHistoryId,
        string? reason,
        Guid? correctionHistoryId,
        OfflineRuleDenial? denial,
        Guid? resolvedBy)
    {
        Outcome = outcome;
        FirstSyncResult = firstSyncResult;
        Spot = spot;
        ConflictHistoryId = conflictHistoryId;
        Reason = reason;
        CorrectionHistoryId = correctionHistoryId;
        Denial = denial;
        ResolvedBy = resolvedBy;
    }

    /// <summary>Исход решения.</summary>
    public OfflineRuleOutcome Outcome { get; }

    /// <summary>
    /// Первый результат синхронизации, который координация записывает в событие: «принято» для
    /// <see cref="OfflineRuleOutcome.Apply"/>, «конфликт» для <see cref="OfflineRuleOutcome.OpenConflict"/>, «отклонено»
    /// для отказа при первом получении. Для конфликта и его разрешения — <c>null</c>.
    /// </summary>
    public SyncResult? FirstSyncResult { get; }

    /// <summary>
    /// Решение правил места по актуальному снимку: что применить для <see cref="OfflineRuleOutcome.Apply"/> и
    /// <see cref="OfflineRuleOutcome.ResolveAutomatically"/> или почему действие невыполнимо. <c>null</c>, если место
    /// не проверялось.
    /// </summary>
    public SpotDecision? Spot { get; }

    /// <summary>Запись истории о конфликте; задана для исходов существующего конфликта.</summary>
    public Guid? ConflictHistoryId { get; }

    /// <summary>Причина ручного разрешения администратором; задана только для <see cref="OfflineRuleOutcome.ResolveByAdmin"/>.</summary>
    public string? Reason { get; }

    /// <summary>
    /// Запись истории об исправлении места, на которое ссылается ручное разрешение; задана только для
    /// <see cref="OfflineRuleOutcome.ResolveByAdmin"/> с исправлением.
    /// </summary>
    public Guid? CorrectionHistoryId { get; }

    /// <summary>Причина отказа; задана только для <see cref="OfflineRuleOutcome.Denied"/>.</summary>
    public OfflineRuleDenial? Denial { get; }

    /// <summary>
    /// Администратор, закрывший конфликт; задан только для <see cref="OfflineRuleOutcome.ResolveByAdmin"/>. О своём
    /// решении он уведомления не получает.
    /// </summary>
    public Guid? ResolvedBy { get; }

    /// <summary>Новое действие принято с решением правил места <paramref name="spot"/>.</summary>
    public static OfflineActionDecision Apply(SpotDecision spot) =>
        new(OfflineRuleOutcome.Apply, SyncResult.Accepted, spot, null, null, null, null, null);

    /// <summary>Новое действие невыполнимо по решению правил места <paramref name="spot"/>: нужен конфликт.</summary>
    public static OfflineActionDecision OpenConflict(SpotDecision spot) =>
        new(OfflineRuleOutcome.OpenConflict, SyncResult.Conflict, spot, null, null, null, null, null);

    /// <summary>Новое действие отклонено по правилам до проверки места.</summary>
    public static OfflineActionDecision Rejected(OfflineRuleDenial denial) =>
        new(OfflineRuleOutcome.Denied, SyncResult.Rejected, null, null, null, null, denial, null);

    /// <summary>Конфликт остаётся открытым; <paramref name="spot"/> — отказ правил места, если место проверялось.</summary>
    public static OfflineActionDecision KeepOpen(Guid conflictHistoryId, SpotDecision? spot) =>
        new(OfflineRuleOutcome.KeepOpen, null, spot, conflictHistoryId, null, null, null, null);

    /// <summary>Конфликт разрешился сам: нужно применить решение правил места <paramref name="spot"/>.</summary>
    public static OfflineActionDecision ResolveAutomatically(Guid conflictHistoryId, SpotDecision spot) =>
        new(OfflineRuleOutcome.ResolveAutomatically, null, spot, conflictHistoryId, null, null, null, null);

    /// <summary>
    /// Конфликт закрыт администратором <paramref name="resolvedBy"/> с причиной и, если было, со ссылкой на исправление
    /// места.
    /// </summary>
    public static OfflineActionDecision ResolveByAdmin(
        Guid conflictHistoryId,
        Guid resolvedBy,
        string reason,
        Guid? correctionHistoryId) =>
        new(OfflineRuleOutcome.ResolveByAdmin, null, null, conflictHistoryId, reason, correctionHistoryId, null, resolvedBy);

    /// <summary>Разрешение конфликта отклонено; конфликт не меняется.</summary>
    public static OfflineActionDecision ResolutionDenied(Guid conflictHistoryId, OfflineRuleDenial denial) =>
        new(OfflineRuleOutcome.Denied, null, null, conflictHistoryId, null, null, denial, null);
}
