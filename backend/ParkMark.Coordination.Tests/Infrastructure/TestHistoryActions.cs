using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.History;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>История и аналитика администратора через настоящий координатор, каждый вызов — в своей области DI.</summary>
public static class TestHistoryActions
{
    /// <summary>
    /// Переводит время теста назад, например на годы раньше начала, чтобы записать старую историю;
    /// <see cref="TestBookingActions.SetTime"/> назад не переводит.
    /// </summary>
    public static void RewindTime(this CoordinationTestHost host, DateTimeOffset at) => host.Time.AdjustTime(at);

    /// <summary>Ищет по истории.</summary>
    public static Task<ScenarioResult<PageView<HistoryItemView>>> SearchHistoryAsync(
        this CoordinationTestHost host,
        Guid adminId,
        HistoryQuery? query = null) =>
        host.CallAsync<IHistoryCoordinator, ScenarioResult<PageView<HistoryItemView>>>(
            history => history.SearchAsync(adminId, query ?? new HistoryQuery(), CancellationToken.None));

    /// <summary>Записи одной страницы поиска (до 100), новые первыми; поиск должен пройти.</summary>
    public static async Task<IReadOnlyList<HistoryItemView>> HistoryItemsAsync(
        this CoordinationTestHost host,
        Guid adminId,
        HistoryQuery? query = null)
    {
        var result = await host.SearchHistoryAsync(adminId, (query ?? new HistoryQuery()) with { Limit = 100 });
        return result.Data?.Items
            ?? throw new InvalidOperationException($"Поиск по истории в тесте отклонён: {result.Error?.Code}.");
    }

    /// <summary>Детали записи истории.</summary>
    public static Task<ScenarioResult<HistoryDetailsView>> GetHistoryDetailsAsync(
        this CoordinationTestHost host,
        Guid adminId,
        Guid historyId) =>
        host.CallAsync<IHistoryCoordinator, ScenarioResult<HistoryDetailsView>>(
            history => history.GetAsync(adminId, historyId, CancellationToken.None));

    /// <summary>Детали записи истории; запись должна найтись.</summary>
    public static async Task<HistoryDetailsView> HistoryDetailsAsync(
        this CoordinationTestHost host,
        Guid adminId,
        Guid historyId)
    {
        var result = await host.GetHistoryDetailsAsync(adminId, historyId);
        return result.Data
            ?? throw new InvalidOperationException($"Детали записи {historyId} в тесте не прочитаны: {result.Error?.Code}.");
    }

    /// <summary>Отчёт о загрузке по этажам и интервалам.</summary>
    public static Task<ScenarioResult<OccupancyAnalyticsView>> GetOccupancyReportAsync(
        this CoordinationTestHost host,
        Guid adminId,
        AnalyticsRange range) =>
        host.CallAsync<IHistoryCoordinator, ScenarioResult<OccupancyAnalyticsView>>(
            history => history.GetOccupancyAsync(adminId, range, CancellationToken.None));

    /// <summary>Отчёт по запросам брони.</summary>
    public static Task<ScenarioResult<RequestAnalyticsView>> GetRequestReportAsync(
        this CoordinationTestHost host,
        Guid adminId,
        DateTimeOffset from,
        DateTimeOffset to) =>
        host.CallAsync<IHistoryCoordinator, ScenarioResult<RequestAnalyticsView>>(
            history => history.GetRequestsAsync(adminId, new AnalyticsRange(from, to), CancellationToken.None));

    /// <summary>
    /// Создаёт вторую парковку с местом и кладёт о нём запись истории через публичные репозитории: координаторы работают
    /// только с парковкой MVP. Возвращает запись.
    /// </summary>
    public static async Task<Guid> AddOtherParkingHistoryAsync(this CoordinationTestHost host)
    {
        var spot = new ParkingSpot("9-1");
        var parking = new Parking("Другая парковка", "Europe/Moscow", CoordinationTestHost.AlternativeAddress);
        parking.AddFloor(new Floor(parking.Id, "9", [spot]));
        var historyId = Guid.NewGuid();
        await host.SeedAsync(async services =>
        {
            await services.GetRequiredService<IParkingRepository>().AddAsync(parking);
            await services.GetRequiredService<IHistoryRepository>().AddAsync(new HistoryEntry(
                historyId,
                parking.Id,
                HistoryActionType.AdminCorrection,
                HistoryStatus.Succeeded,
                host.Time.GetUtcNow(),
                adminDetails: new AdminActionHistoryDetails(historyId, spot.Id, SpotStatus.Free, SpotStatus.Unavailable)));
        });
        return historyId;
    }

    /// <summary>
    /// Кладёт запись о действии администратора над местом парковки MVP без вида действия — как у записей, сделанных до
    /// появления вида действия в истории, — через публичный репозиторий. Возвращает запись.
    /// </summary>
    public static async Task<Guid> AddAdminRecordWithoutKindAsync(
        this CoordinationTestHost host,
        Guid spotId,
        DateTimeOffset at,
        SpotStatus previous,
        SpotStatus next)
    {
        var historyId = Guid.NewGuid();
        await host.SeedAsync(services => services.GetRequiredService<IHistoryRepository>().AddAsync(new HistoryEntry(
            historyId,
            host.ParkingId,
            HistoryActionType.AdminCorrection,
            HistoryStatus.Succeeded,
            at,
            adminDetails: new AdminActionHistoryDetails(historyId, spotId, previous, next))));
        return historyId;
    }

    /// <summary>
    /// Кладёт <paramref name="count"/> записей о действиях администратора над местом одной транзакцией через публичный
    /// репозиторий, по секунде друг от друга начиная с текущего времени теста: столько записей сценариями долго
    /// создавать, а проверяется только размер страницы. Возвращает записи в порядке времени.
    /// </summary>
    public static async Task<IReadOnlyList<Guid>> AddAdminHistoryBatchAsync(
        this CoordinationTestHost host,
        Guid spotId,
        int count)
    {
        var start = host.Time.GetUtcNow();
        var ids = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        await host.SeedAsync(async services =>
        {
            var history = services.GetRequiredService<IHistoryRepository>();
            for (var i = 0; i < count; i++)
            {
                await history.AddAsync(new HistoryEntry(
                    ids[i],
                    host.ParkingId,
                    HistoryActionType.AdminCorrection,
                    HistoryStatus.Succeeded,
                    start.AddSeconds(i),
                    adminDetails: new AdminActionHistoryDetails(ids[i], spotId, SpotStatus.Free, SpotStatus.Free)));
            }
        });
        return ids;
    }
}
