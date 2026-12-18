using System.Text.Json.Serialization;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.ExternalChannels.Push;

/// <summary>Исход одной попытки отправить push на одно устройство.</summary>
public enum PushDeliveryResult
{
    /// <summary>Канал принял сообщение для устройства.</summary>
    Delivered,

    /// <summary>Отправка не удалась; подписка, возможно, ещё действует.</summary>
    Failed,

    /// <summary>Канал сообщил, что подписка больше недействительна: её нужно отозвать.</summary>
    SubscriptionInvalid
}

/// <summary>Сообщение push об уведомлении.</summary>
/// <param name="NotificationId">Уведомление, о котором сообщение.</param>
/// <param name="Type">Вид уведомления.</param>
/// <param name="Title">Тема.</param>
/// <param name="Body">Текст.</param>
/// <param name="Url">Адрес экрана, который открывает push.</param>
/// <param name="ExpiresAt">Срок действия push для расчёта TTL у провайдера.</param>
public sealed record PushMessage(
    Guid NotificationId, NotificationType Type, string Title, string Body, string Url,
    [property: JsonIgnore] DateTimeOffset? ExpiresAt = null);

/// <summary>
/// Отправка Web Push на одно устройство. Канал сам не повторяет: повтор доставки решает координация. Координация
/// вызывает его только после фиксации сценария, поэтому сбой отправки сохранённого не отменяет.
/// </summary>
public interface IWebPushSender
{
    /// <summary>Отправляет сообщение по подписке устройства и возвращает исход попытки.</summary>
    Task<PushDeliveryResult> SendAsync(PushSubscription subscription, PushMessage message, CancellationToken ct);
}
