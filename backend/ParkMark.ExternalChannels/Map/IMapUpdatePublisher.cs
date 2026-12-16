namespace ParkMark.ExternalChannels.Map;

/// <summary>
/// Сигнал «карта изменилась» подключённым клиентам. Сигнал несёт только список мест: данные карты клиент читает сам.
/// Координация отправляет его один раз на сценарий, после фиксации; сбой сигнала сохранённого не отменяет.
/// </summary>
public interface IMapUpdatePublisher
{
    /// <summary>Сообщает клиентам парковки, что указанные места изменились.</summary>
    Task PublishAsync(Guid parkingId, IReadOnlyCollection<Guid> spotIds, CancellationToken ct);
}
