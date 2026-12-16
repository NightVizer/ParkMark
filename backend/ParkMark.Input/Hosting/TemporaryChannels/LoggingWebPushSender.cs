using ParkMark.ExternalChannels.Push;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Hosting.TemporaryChannels;

/// <summary>
/// Временная отправка push, пока нет настоящего Web Push: пишет событие журнала без адреса доставки и ключей и
/// отвечает «не доставлено». Уведомление остаётся в списке, повторы ограничены правилами доставки.
/// </summary>
internal sealed class LoggingWebPushSender(IAppLogger<LoggingWebPushSender> logger) : IWebPushSender
{
    /// <inheritdoc />
    public Task<PushDeliveryResult> SendAsync(PushSubscription subscription, PushMessage message, CancellationToken ct)
    {
        logger.Log(LogSeverity.Info, new LogEntry(
            "push.stub",
            "Push об уведомлении {NotificationId} ({NotificationType}) не отправлен: канал push временный",
            ("NotificationId", message?.NotificationId),
            ("NotificationType", message?.Type)));
        return Task.FromResult(PushDeliveryResult.Failed);
    }
}
