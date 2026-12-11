using ParkMark.Models;

namespace ParkMark.BusinessLogic.Notifications;

/// <summary>
/// Уведомление, которое нужно создать: получатель, вид, тема, текст и ключ дедупликации «событие + вид + получатель».
/// Координация создаёт по нему <c>Notification</c>; сохранённое сообщение доступно в списке уведомлений и при сбое push.
/// </summary>
public sealed class NotificationDecision
{
    private NotificationDecision(
        Guid recipientId, NotificationType type, string title, string body, string? reason, string dedupKey, Guid? questionId)
    {
        RecipientId = recipientId;
        Type = type;
        Title = title;
        Body = body;
        Reason = reason;
        DedupKey = dedupKey;
        QuestionId = questionId;
    }

    /// <summary>Получатель уведомления.</summary>
    public Guid RecipientId { get; }

    /// <summary>Вид уведомления.</summary>
    public NotificationType Type { get; }

    /// <summary>Тема уведомления.</summary>
    public string Title { get; }

    /// <summary>Текст уведомления.</summary>
    public string Body { get; }

    /// <summary>Причина, указанная администратором, или причина окончания брони; иначе <c>null</c>.</summary>
    public string? Reason { get; }

    /// <summary>Ключ дедупликации: ключ события, вид уведомления и получатель.</summary>
    public string DedupKey { get; }

    /// <summary>Вопрос владельцу, на который ссылается уведомление с вопросом; иначе <c>null</c>.</summary>
    public Guid? QuestionId { get; }

    /// <summary>Создаёт уведомление и строит его ключ дедупликации из ключа события, вида и получателя.</summary>
    internal static NotificationDecision Create(
        string eventKey,
        Guid recipientId,
        NotificationType type,
        string title,
        string body,
        string? reason = null,
        Guid? questionId = null) =>
        new(recipientId, type, title, body, reason, $"{eventKey}:{type}:{recipientId:N}", questionId);
}
