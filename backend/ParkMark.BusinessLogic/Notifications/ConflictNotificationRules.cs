using ParkMark.BusinessLogic.Offline;
using ParkMark.Models;

namespace ParkMark.BusinessLogic.Notifications;

/// <summary>
/// Сообщения администраторам об офлайн-конфликтах. Поводы — открытие конфликта и его автоматическое разрешение;
/// получателей (всех действующих администраторов) передаёт координация.
/// </summary>
internal sealed class ConflictNotificationRules
{
    /// <summary>Создаёт сообщение каждому администратору; порядок — по идентификатору получателя.</summary>
    public IReadOnlyList<NotificationDecision> Build(OfflineActionDecision change, IReadOnlySet<Guid> adminIds, string eventKey)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(adminIds);
        if (adminIds.Contains(Guid.Empty))
            throw new ArgumentException("Нужны идентификаторы администраторов.", nameof(adminIds));

        (NotificationType Type, string Title, string Body)? message = change.Outcome switch
        {
            OfflineRuleOutcome.OpenConflict => (
                NotificationType.ConflictDetected,
                "Офлайн-конфликт",
                "Действие сотрудника без связи не удалось применить к месту. Нужно решение администратора."),
            OfflineRuleOutcome.ResolveAutomatically => (
                NotificationType.ConflictResolved,
                "Офлайн-конфликт разрешён",
                "Офлайн-конфликт разрешился сам: действие сотрудника применено к месту."),
            _ => null
        };
        if (message is not { } content)
            return [];

        return adminIds
            .Order()
            .Select(adminId => NotificationDecision.Create(eventKey, adminId, content.Type, content.Title, content.Body))
            .ToList();
    }
}
