using System.Collections.Concurrent;
using ParkMark.ExternalChannels.Map;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Один сигнал «карта изменилась»: парковка и изменённые места.</summary>
public sealed record RecordedMapUpdate(Guid ParkingId, IReadOnlyList<Guid> SpotIds);

/// <summary>Сигнал карты, который запоминает сигналы вместо отправки клиентам.</summary>
public sealed class RecordingMapUpdatePublisher : IMapUpdatePublisher
{
    private readonly ConcurrentQueue<RecordedMapUpdate> _updates = new();

    /// <summary>Сигналы в порядке отправки.</summary>
    public IReadOnlyList<RecordedMapUpdate> Updates => _updates.ToArray();

    /// <summary>Если задано, сигнал после записи падает с этим сообщением, как недоступный канал.</summary>
    public string? FailWith { get; set; }

    /// <summary>Вызывается при каждом сигнале, например чтобы посмотреть, что в этот момент видно на карте.</summary>
    public Func<Task>? OnPublish { get; set; }

    /// <summary>Запоминает сигнал.</summary>
    public async Task PublishAsync(Guid parkingId, IReadOnlyCollection<Guid> spotIds, CancellationToken ct)
    {
        _updates.Enqueue(new RecordedMapUpdate(parkingId, spotIds.ToArray()));
        if (OnPublish is { } onPublish)
            await onPublish();
        if (FailWith is { } message)
            throw new InvalidOperationException(message);
    }
}
