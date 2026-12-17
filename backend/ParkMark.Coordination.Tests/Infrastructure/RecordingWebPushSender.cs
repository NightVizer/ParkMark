using System.Collections.Concurrent;
using ParkMark.ExternalChannels.Push;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Один отправленный push: кому, на какой адрес доставки, с какими ключами и какое сообщение.</summary>
public sealed record RecordedPush(Guid? UserId, string? Endpoint, string? P256dh, string? Auth, PushMessage Message);

/// <summary>
/// Отправка push, которая запоминает сообщения вместо отправки на устройства. По умолчанию «доставляет»; исход
/// попытки задаёт <see cref="Respond"/>.
/// </summary>
public sealed class RecordingWebPushSender : IWebPushSender
{
    private readonly ConcurrentQueue<RecordedPush> _pushes = new();

    /// <summary>Отправленные push в порядке отправки, в том числе неудачные.</summary>
    public IReadOnlyList<RecordedPush> Pushes => _pushes.ToArray();

    /// <summary>Вызывается при каждой отправке, например чтобы посмотреть, что в этот момент сохранено.</summary>
    public Func<RecordedPush, Task>? OnSend { get; set; }

    /// <summary>
    /// Исход попытки по отправленному push; без него — <see cref="PushDeliveryResult.Delivered"/>. Исключение из него
    /// изображает сбой канала.
    /// </summary>
    public Func<RecordedPush, PushDeliveryResult>? Respond { get; set; }

    /// <summary>Запоминает сообщение и возвращает исход попытки.</summary>
    public async Task<PushDeliveryResult> SendAsync(PushSubscription subscription, PushMessage message, CancellationToken ct)
    {
        var push = new RecordedPush(subscription.UserId, subscription.Endpoint, subscription.P256dh, subscription.Auth, message);
        _pushes.Enqueue(push);
        if (OnSend is { } onSend)
            await onSend(push);
        return Respond is { } respond ? respond(push) : PushDeliveryResult.Delivered;
    }
}
