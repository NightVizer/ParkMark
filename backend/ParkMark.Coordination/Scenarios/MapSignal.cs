using ParkMark.ExternalChannels.Map;

namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Сигнал «карта изменилась»: один на сценарий, после фиксации, со всеми местами, которые сценарий отметил
/// изменёнными, — сменилось состояние места или его скрытое закрепление.
/// </summary>
internal sealed class MapSignal(IMapUpdatePublisher map)
{
    private const string Key = "map-updated";

    /// <summary>Отмечает место изменённым и регистрирует один сигнал карты на сценарий.</summary>
    public void Publish(ScenarioScope scope, Guid parkingId, Guid spotId)
    {
        ArgumentNullException.ThrowIfNull(scope);

        scope.AddChangedSpot(spotId);
        scope.AfterCommitOnce(Key, ct => map.PublishAsync(parkingId, scope.ChangedSpotIds.ToArray(), ct));
    }
}
