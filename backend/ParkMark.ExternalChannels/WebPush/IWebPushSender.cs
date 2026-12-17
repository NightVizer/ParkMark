namespace ParkMark.ExternalChannels.WebPush;
public interface IWebPushSender
{
    Task<WebPushSendOutcome> SendAsync(
        WebPushMessage message,
        PushSubscriptionData subscription,
        CancellationToken ct = default);
}
public sealed record WebPushMessage(
    Guid NotificationId,
    string Title,
    string Body);

public sealed record PushSubscriptionData(
    string Endpoint,
    string P256dh,
    string Auth);

public enum WebPushSendOutcome
{
    Accepted,
    InvalidSubscription,
    Failed
}