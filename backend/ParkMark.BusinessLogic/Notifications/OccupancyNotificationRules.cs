using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;

namespace ParkMark.BusinessLogic.Notifications;

/// <summary>
/// Сообщения владельцам занятий: ночной вопрос и итог ответа «уехал», вопрос администратора и сообщения об
/// освобождении места администратором, в том числе «Освободить все». В сообщении с вопросом сохраняется ссылка на
/// вопрос. Уведомление администратору об ответе владельца отложено: в моделях нет такого вида уведомления.
/// </summary>
internal sealed class OccupancyNotificationRules
{
    /// <summary>Ночной вопрос владельцу или итог ответа «уехал».</summary>
    public IReadOnlyList<NotificationDecision> BuildNight(NightOccupancyDecision change, Guid? questionId, string eventKey)
    {
        ArgumentNullException.ThrowIfNull(change);

        return change.Outcome switch
        {
            NightOccupancyOutcome.MarkAndAsk =>
            [
                NotificationDecision.Create(
                    eventKey,
                    Owner(change.OwnerId),
                    NotificationType.NightConfirmationRequested,
                    "Вы ещё на парковке?",
                    "Место всё ещё отмечено как занятое вами. Ответьте, вы ещё здесь или уже уехали.",
                    questionId: RequiredQuestion(questionId))
            ],
            NightOccupancyOutcome.Release =>
                [SpotReleased(eventKey, Owner(change.OwnerId), "Вы ответили, что уехали, поэтому место освобождено.", null)],
            _ => []
        };
    }

    /// <summary>Вопрос администратора владельцу или сообщения об освобождении места администратором.</summary>
    public IReadOnlyList<NotificationDecision> BuildAdmin(AdminCorrectionDecision change, Guid? questionId, string eventKey)
    {
        ArgumentNullException.ThrowIfNull(change);

        return change.Outcome switch
        {
            AdminCorrectionOutcome.AskOwner =>
            [
                NotificationDecision.Create(
                    eventKey,
                    SingleRecipient(change),
                    NotificationType.MoveRequested,
                    "Просьба переставить машину",
                    "Администратор просит переставить машину. Ответьте, уберёте ли вы её.",
                    reason: change.Reason,
                    questionId: RequiredQuestion(questionId))
            ],
            AdminCorrectionOutcome.Release =>
            [
                SpotReleased(
                    eventKey,
                    SingleRecipient(change),
                    change.AdminReplyRecipientId is null
                        ? "Администратор освободил занятое вами место."
                        : "Вы ответили, что уберёте машину, поэтому место освобождено.",
                    change.Reason)
            ],
            AdminCorrectionOutcome.ReleaseAll => change.RecipientIds
                .Distinct()
                .Select(recipientId => SpotReleased(
                    eventKey,
                    recipientId,
                    "Администратор освободил все занятые места парковки, в том числе ваше.",
                    change.Reason))
                .ToList(),
            _ => []
        };
    }

    private static NotificationDecision SpotReleased(string eventKey, Guid ownerId, string body, string? reason) =>
        NotificationDecision.Create(eventKey, ownerId, NotificationType.SpotReleased, "Место освобождено", body, reason);

    private static Guid Owner(Guid? ownerId) =>
        ownerId ?? throw new ArgumentException("В решении нет владельца занятия.", nameof(ownerId));

    private static Guid SingleRecipient(AdminCorrectionDecision change) =>
        change.RecipientIds.Count == 1
            ? change.RecipientIds[0]
            : throw new ArgumentException("Решение о занятии одного места должно называть одного владельца.", nameof(change));

    private static Guid RequiredQuestion(Guid? questionId) =>
        questionId is { } id && id != Guid.Empty
            ? id
            : throw new ArgumentException("Вопрос владельцу требует идентификатора вопроса.", nameof(questionId));
}
