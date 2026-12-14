using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Offline;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Очередь офлайн-действий и разбор конфликтов через настоящие координаторы, каждый вызов — в своей области DI.</summary>
public static class TestOfflineActions
{
    /// <summary>Причина решений администратора по конфликтам в тестах.</summary>
    public const string Reason = "Разобрано на месте";

    /// <summary>Офлайн-«Занял» с новым или указанным идентификатором клиентского события.</summary>
    public static OfflineEventCommand OfflineOccupy(
        Guid spotId,
        int sequence = 1,
        Guid? clientEventId = null,
        DateTimeOffset? deviceCreatedAt = null) =>
        new(clientEventId ?? Guid.NewGuid(), sequence, OccupancyStatus.Occupy, spotId,
            deviceCreatedAt ?? TestParkingActions.DeviceTime);

    /// <summary>Офлайн-«Освободить» с новым или указанным идентификатором клиентского события.</summary>
    public static OfflineEventCommand OfflineRelease(
        Guid spotId,
        int sequence = 1,
        Guid? clientEventId = null,
        DateTimeOffset? deviceCreatedAt = null) =>
        new(clientEventId ?? Guid.NewGuid(), sequence, OccupancyStatus.Release, spotId,
            deviceCreatedAt ?? TestParkingActions.DeviceTime);

    /// <summary>Передаёт очередь офлайн-действий сотрудника.</summary>
    public static Task<ScenarioResult<OfflineSyncView>> SubmitOfflineAsync(
        this CoordinationTestHost host,
        Guid userId,
        params OfflineEventCommand[] events) =>
        host.CallAsync<IOfflineSyncCoordinator, ScenarioResult<OfflineSyncView>>(
            offline => offline.SubmitAsync(userId, events, CancellationToken.None));

    /// <summary>Передаёт одно офлайн-действие и возвращает его исход; очередь должна быть принята.</summary>
    public static async Task<OfflineEventResultView> SubmitOneOfflineAsync(
        this CoordinationTestHost host,
        Guid userId,
        OfflineEventCommand command)
    {
        var result = await host.SubmitOfflineAsync(userId, command);
        return Assert.Single(result.Data?.Results
            ?? throw new InvalidOperationException($"Очередь в тесте отклонена: {result.Error?.Code}."));
    }

    /// <summary>
    /// Регистрирует офлайн-конфликт сотрудника о «Занял» на месте и возвращает конфликт из списка администратора.
    /// </summary>
    public static async Task<ConflictView> RegisterOccupyConflictAsync(
        this CoordinationTestHost host,
        Guid userId,
        Guid spotId,
        Guid adminId) =>
        await host.RegisterConflictAsync(userId, OfflineOccupy(spotId), adminId);

    /// <summary>Регистрирует офлайн-конфликт сотрудника по действию и возвращает конфликт из списка администратора.</summary>
    public static async Task<ConflictView> RegisterConflictAsync(
        this CoordinationTestHost host,
        Guid userId,
        OfflineEventCommand command,
        Guid adminId)
    {
        var outcome = await host.SubmitOneOfflineAsync(userId, command);
        if (outcome.Result != SyncResult.Conflict)
            throw new InvalidOperationException($"Действие в тесте не стало конфликтом: {outcome.Result} {outcome.ReasonCode}.");

        var all = await host.AllConflictsAsync(adminId);
        return all.Single(conflict => conflict.Spot.SpotId == command.SpotId
            && conflict.User?.Id == userId
            && conflict.Action == command.Action
            && !conflict.Resolved
            && conflict.CreatedAt == host.Time.GetUtcNow());
    }

    /// <summary>Страница офлайн-конфликтов глазами администратора.</summary>
    public static Task<ScenarioResult<PageView<ConflictView>>> ListConflictsAsync(
        this CoordinationTestHost host,
        Guid adminId,
        ConflictState? state = null,
        string? cursor = null,
        int? limit = null) =>
        host.CallAsync<IConflictAdminCoordinator, ScenarioResult<PageView<ConflictView>>>(conflicts =>
            conflicts.ListConflictsAsync(adminId, new ConflictQuery(state, cursor, limit), CancellationToken.None));

    /// <summary>Все конфликты на одной странице; список должен открыться.</summary>
    public static async Task<IReadOnlyList<ConflictView>> AllConflictsAsync(
        this CoordinationTestHost host,
        Guid adminId,
        ConflictState? state = null)
    {
        var result = await host.ListConflictsAsync(adminId, state, limit: 100);
        return result.Data?.Items
            ?? throw new InvalidOperationException($"Список конфликтов в тесте отклонён: {result.Error?.Code}.");
    }

    /// <summary>Конфликт из списка администратора по идентификатору; конфликт должен быть.</summary>
    public static async Task<ConflictView> GetConflictAsync(this CoordinationTestHost host, Guid adminId, Guid historyId) =>
        (await host.AllConflictsAsync(adminId)).Single(conflict => conflict.HistoryId == historyId);

    /// <summary>Решение администратора по конфликту.</summary>
    public static Task<ScenarioResult<ConflictView>> ResolveConflictAsync(
        this CoordinationTestHost host,
        Guid adminId,
        Guid historyId,
        AdminActionKind? correction = null,
        string reason = Reason) =>
        host.CallAsync<IConflictAdminCoordinator, ScenarioResult<ConflictView>>(conflicts =>
            conflicts.ResolveConflictAsync(
                adminId, historyId, new ResolveConflictCommand(reason, correction), CancellationToken.None));

    /// <summary>
    /// Записи истории о конфликтах (OfflineConflictDetected и OfflineConflictResolved) по времени. Записи без
    /// инициатора, а истории не видно через координацию до тикета 10, поэтому тест читает её через репозиторий.
    /// </summary>
    public static async Task<IReadOnlyList<HistoryEntry>> GetConflictHistoryAsync(this CoordinationTestHost host)
    {
        await using var scope = host.CreateScope();
        var page = await scope.ServiceProvider.GetRequiredService<IHistoryRepository>()
            .GetByDetailsKindAsync(HistoryDetailKind.OccupancyEvent, cursor: null, limit: 1000);
        return page.Items
            .Where(entry => entry.ActionType is HistoryActionType.OfflineConflictDetected
                or HistoryActionType.OfflineConflictResolved)
            .OrderBy(entry => entry.CreatedAt)
            .ToArray();
    }

    /// <summary>Все записи истории по времени: тест проверяет, что повтор ничего не записал.</summary>
    public static async Task<int> CountHistoryAsync(this CoordinationTestHost host)
    {
        await using var scope = host.CreateScope();
        var history = scope.ServiceProvider.GetRequiredService<IHistoryRepository>();
        var count = 0;
        foreach (var kind in Enum.GetValues<HistoryDetailKind>())
            count += (await history.GetByDetailsKindAsync(kind, cursor: null, limit: 10_000)).Items.Count;
        return count;
    }
}
