using ParkMark.ExternalChannels.Map;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Hosting.TemporaryChannels;

/// <summary>
/// Временный сигнал «карта изменилась», пока нет настоящего канала: пишет в журнал число изменённых мест. Клиент
/// узнаёт об изменениях, когда сам запрашивает карту.
/// </summary>
internal sealed class LoggingMapUpdatePublisher(IAppLogger<LoggingMapUpdatePublisher> logger) : IMapUpdatePublisher
{
    /// <inheritdoc />
    public Task PublishAsync(Guid parkingId, IReadOnlyCollection<Guid> spotIds, CancellationToken ct)
    {
        logger.Log(LogSeverity.Info, new LogEntry(
            "map.stub",
            "Сигнал карты парковки {ParkingId} не отправлен: канал временный; изменено мест: {SpotCount}",
            ("ParkingId", parkingId),
            ("SpotCount", spotIds?.Count ?? 0)));
        return Task.CompletedTask;
    }
}
