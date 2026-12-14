using System.Collections.Concurrent;
using ParkMark.ExternalChannels.Push;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Один отправленный push: кому, на какой адрес доставки и какое сообщение.</summary>
public sealed record RecordedPush(Guid? UserId, string? Endpoint, PushMessage Message);

/// <summary>Отправка push, которая запоминает сообщения вместо отправки на устройства и всегда «доставляет».</summary>
public sealed class RecordingWebPushSender : IWebPushSender
{
    private readonly ConcurrentQueue<RecordedPush> _pushes = new();

    /// <summary>Отправленные push в порядке отправки.</summary>
    public IReadOnlyList<RecordedPush> Pushes => _pushes.ToArray();

    /// <summary>Вызывается при каждой отправке, например чтобы посмотреть, что в этот момент сохранено.</summary>
    public Func<RecordedPush, Task>? OnSend { get; set; }

    /// <summary>Запоминает сообщение.</summary>
    public async Task<PushDeliveryResult> SendAsync(PushSubscription subscription, PushMessage message, CancellationToken ct)
    {
        var push = new RecordedPush(subscription.UserId, subscription.Endpoint, message);
        _pushes.Enqueue(push);
        if (OnSend is { } onSend)
            await onSend(push);
        return PushDeliveryResult.Delivered;
    }
}
