using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.ParkingActions;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Смена парковочного дня и ответ на ночной вопрос через настоящие координаторы, каждый вызов — в своей области DI.</summary>
public static class TestNightActions
{
    /// <summary>Полночь парковки (Москва), которой заканчивается первый день теста: 15.12.2026 00:00 МСК.</summary>
    public static readonly DateTimeOffset FirstMidnight = new(2026, 12, 14, 21, 0, 0, TimeSpan.Zero);

    /// <summary>Обрабатывает наступившие полуночи, как один проход «Запуска по времени».</summary>
    public static Task<DueRunReport> ProcessDueMidnightsAsync(this CoordinationTestHost host) =>
        host.CallAsync<IParkingDayCoordinator, DueRunReport>(
            parkingDay => parkingDay.ProcessDueMidnightsAsync(CancellationToken.None));

    /// <summary>Отвечает на ночной вопрос: «ещё здесь» (<paramref name="stillHere"/>) или «уехал».</summary>
    public static Task<ScenarioResult<OccupancyResultView>> AnswerNightCheckAsync(
        this CoordinationTestHost host,
        Guid userId,
        Guid spotId,
        bool stillHere) =>
        host.CallAsync<IOccupancyCoordinator, ScenarioResult<OccupancyResultView>>(
            occupancy => occupancy.AnswerNightCheckAsync(userId, spotId, stillHere, CancellationToken.None));

    /// <summary>
    /// Записи истории ночной проверки места (NightQuestioned и NightConfirmed) по времени. У NightQuestioned нет
    /// инициатора, а истории не видно через координацию до тикета 10, поэтому тест читает её через репозиторий.
    /// </summary>
    public static async Task<IReadOnlyList<HistoryEntry>> GetNightHistoryAsync(this CoordinationTestHost host, Guid spotId)
    {
        await using var scope = host.CreateScope();
        var page = await scope.ServiceProvider.GetRequiredService<IHistoryRepository>()
            .GetByDetailsKindAsync(HistoryDetailKind.OccupancyEvent, cursor: null, limit: 1000);
        return page.Items
            .Where(entry => entry.ActionType is HistoryActionType.NightQuestioned or HistoryActionType.NightConfirmed)
            .Where(entry => entry.OccupancyDetails?.SpotId == spotId)
            .OrderBy(entry => entry.CreatedAt)
            .ToArray();
    }

    /// <summary>
    /// Кладёт задание полуночи прямо в БД: второе задание на ту же полночь и задание чужой парковки сценарием не
    /// создать (исключение тестов тикета 08 в спецификации).
    /// </summary>
    public static Task AddMidnightTriggerAsync(this CoordinationTestHost host, DateTimeOffset runAt, Guid? parkingId = null) =>
        host.SeedAsync(services => services.GetRequiredService<ISchedulerRepository>()
            .AddAsync(ScheduledTrigger.ForParkingMidnight(parkingId ?? host.ParkingId, runAt)));
}
