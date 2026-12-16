using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.ParkingActions;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>«Занял», «Освободить» и карта через настоящие координаторы, каждый вызов — в своей области DI.</summary>
public static class TestParkingActions
{
    /// <summary>Время на устройстве в отметках теста.</summary>
    public static readonly DateTimeOffset DeviceTime = CoordinationTestHost.StartTime.AddSeconds(-5);

    /// <summary>Отмечает «Занял» с новым или указанным идентификатором клиентского события.</summary>
    public static Task<ScenarioResult<OccupancyResultView>> OccupyAsync(
        this CoordinationTestHost host,
        Guid userId,
        Guid spotId,
        Guid? clientEventId = null) =>
        host.CallAsync<IOccupancyCoordinator, ScenarioResult<OccupancyResultView>>(occupancy => occupancy.OccupyAsync(
            userId, spotId, new ManualActionCommand(clientEventId ?? Guid.NewGuid(), DeviceTime), CancellationToken.None));

    /// <summary>Отмечает «Освободить» с новым или указанным идентификатором клиентского события.</summary>
    public static Task<ScenarioResult<OccupancyResultView>> ReleaseAsync(
        this CoordinationTestHost host,
        Guid userId,
        Guid spotId,
        Guid? clientEventId = null) =>
        host.CallAsync<IOccupancyCoordinator, ScenarioResult<OccupancyResultView>>(occupancy => occupancy.ReleaseAsync(
            userId, spotId, new ManualActionCommand(clientEventId ?? Guid.NewGuid(), DeviceTime), CancellationToken.None));

    /// <summary>Читает карту парковки глазами пользователя.</summary>
    public static Task<ScenarioResult<ParkingMapView>> GetMapAsync(this CoordinationTestHost host, Guid userId) =>
        host.CallAsync<IParkingMapCoordinator, ScenarioResult<ParkingMapView>>(
            map => map.GetMapAsync(userId, CancellationToken.None));

    /// <summary>Возвращает место с карты пользователя; карта должна читаться.</summary>
    public static async Task<SpotView> GetSpotAsync(this CoordinationTestHost host, Guid userId, Guid spotId)
    {
        var map = await host.GetMapAsync(userId);
        return map.Data?.Floors.SelectMany(floor => floor.Spots).Single(spot => spot.Id == spotId)
            ?? throw new InvalidOperationException($"Карта не прочитана: {map.Error?.Code}.");
    }

    /// <summary>
    /// Записи истории, начатые пользователем, новые первыми. Истории не видно через координацию до тикета 10,
    /// поэтому тест читает её через публичный репозиторий (решение пользователя 14.12.2026).
    /// </summary>
    public static async Task<IReadOnlyList<HistoryEntry>> GetHistoryByInitiatorAsync(
        this CoordinationTestHost host,
        Guid userId)
    {
        await using var scope = host.CreateScope();
        var page = await scope.ServiceProvider.GetRequiredService<IHistoryRepository>()
            .GetByUserIdAsync(userId, cursor: null, limit: 100);
        return page.Items;
    }

    /// <summary>Сохранённая отметка по идентификатору клиентского события или <see langword="null"/>.</summary>
    public static async Task<OccupancyEvent?> FindOccupancyEventAsync(this CoordinationTestHost host, Guid clientEventId)
    {
        await using var scope = host.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IOccupancyEventRepository>()
            .GetByClientEventIdAsync(clientEventId);
    }
}
