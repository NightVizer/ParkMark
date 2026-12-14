using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.ParkingActions;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>
/// Действия администратора над местом и ответ владельца на вопрос администратора через настоящие координаторы,
/// каждый вызов — в своей области DI.
/// </summary>
public static class TestAdminActions
{
    /// <summary>Причина действий администратора в тестах.</summary>
    public const string Reason = "Уборка снега";

    /// <summary>Закрывает место.</summary>
    public static Task<ScenarioResult<AdminSpotActionView>> CloseSpotAsync(
        this CoordinationTestHost host,
        Guid adminId,
        Guid spotId,
        string reason = Reason) =>
        host.CallAsync<IAdminSpotCoordinator, ScenarioResult<AdminSpotActionView>>(
            admin => admin.CloseSpotAsync(adminId, spotId, reason, CancellationToken.None));

    /// <summary>Открывает место.</summary>
    public static Task<ScenarioResult<AdminSpotActionView>> ReopenSpotAsync(
        this CoordinationTestHost host,
        Guid adminId,
        Guid spotId,
        string reason = Reason) =>
        host.CallAsync<IAdminSpotCoordinator, ScenarioResult<AdminSpotActionView>>(
            admin => admin.ReopenSpotAsync(adminId, spotId, reason, CancellationToken.None));

    /// <summary>Освобождает место: по умолчанию с вопросом владельцу.</summary>
    public static Task<ScenarioResult<AdminSpotActionView>> AdminReleaseSpotAsync(
        this CoordinationTestHost host,
        Guid adminId,
        Guid spotId,
        bool doNotAskOwner = false,
        string reason = Reason) =>
        host.CallAsync<IAdminSpotCoordinator, ScenarioResult<AdminSpotActionView>>(
            admin => admin.ReleaseSpotAsync(adminId, spotId, reason, doNotAskOwner, CancellationToken.None));

    /// <summary>Назначает место сотруднику <paramref name="targetUserId"/> или, без него, самому администратору.</summary>
    public static Task<ScenarioResult<AdminSpotActionView>> AssignSpotAsync(
        this CoordinationTestHost host,
        Guid adminId,
        Guid spotId,
        Guid? targetUserId,
        string reason = Reason) =>
        host.CallAsync<IAdminSpotCoordinator, ScenarioResult<AdminSpotActionView>>(
            admin => admin.AssignSpotAsync(adminId, spotId, targetUserId, reason, CancellationToken.None));

    /// <summary>«Освободить все».</summary>
    public static Task<ScenarioResult<ReleaseAllView>> ReleaseAllAsync(
        this CoordinationTestHost host,
        Guid adminId,
        string reason = Reason) =>
        host.CallAsync<IAdminSpotCoordinator, ScenarioResult<ReleaseAllView>>(
            admin => admin.ReleaseAllAsync(adminId, reason, CancellationToken.None));

    /// <summary>Ответ владельца на вопрос администратора: «уберу» или «нет».</summary>
    public static Task<ScenarioResult<OccupancyResultView>> AnswerMoveRequestAsync(
        this CoordinationTestHost host,
        Guid userId,
        Guid spotId,
        bool willMove) =>
        host.CallAsync<IOccupancyCoordinator, ScenarioResult<OccupancyResultView>>(
            occupancy => occupancy.AnswerMoveRequestAsync(userId, spotId, willMove, CancellationToken.None));

    /// <summary>
    /// Записи истории о действиях администратора, по времени. Истории не видно через координацию до тикета 10,
    /// поэтому тест читает её через публичный репозиторий (решение пользователя 14.12.2026).
    /// </summary>
    public static async Task<IReadOnlyList<HistoryEntry>> GetAdminHistoryAsync(this CoordinationTestHost host)
    {
        await using var scope = host.CreateScope();
        var page = await scope.ServiceProvider.GetRequiredService<IHistoryRepository>()
            .GetByDetailsKindAsync(HistoryDetailKind.AdminAction, cursor: null, limit: 1000);
        return page.Items.OrderBy(entry => entry.CreatedAt).ToArray();
    }

    /// <summary>Запись истории по идентификатору; запись должна быть.</summary>
    public static async Task<HistoryEntry> GetHistoryEntryAsync(this CoordinationTestHost host, Guid historyId)
    {
        await using var scope = host.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IHistoryRepository>().GetByIdAsync(historyId)
            ?? throw new InvalidOperationException($"Записи истории {historyId} нет.");
    }

    /// <summary>
    /// Открытый вопрос администратора о месте или <see langword="null"/>. Хранение вопроса — новый метод доступа к
    /// БД тикета 07; сценарий его не показывает, поэтому тест хранения читает вопрос через репозиторий.
    /// </summary>
    public static async Task<AdminQuestion?> FindOpenAdminQuestionAsync(this CoordinationTestHost host, Guid spotId)
    {
        await using var scope = host.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAdminQuestionRepository>().GetOpenBySpotIdAsync(spotId);
    }

    /// <summary>Вопрос администратора по идентификатору или <see langword="null"/>.</summary>
    public static async Task<AdminQuestion?> FindAdminQuestionAsync(this CoordinationTestHost host, Guid questionId)
    {
        await using var scope = host.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAdminQuestionRepository>().GetByIdAsync(questionId);
    }

    /// <summary>
    /// Кладёт открытый вопрос администратора через публичные репозитории — для состояний, которые сценарием не создать,
    /// например вопроса о прежнем занятии, оставшегося открытым. Возвращает вопрос.
    /// </summary>
    public static async Task<Guid> AddAdminQuestionAsync(
        this CoordinationTestHost host,
        Guid spotId,
        Guid ownerId,
        Guid adminId,
        DateTimeOffset occupancyVersion,
        DateTimeOffset createdAt)
    {
        var historyId = await host.AddAdminHistoryAsync(spotId, ownerId);
        var question = new AdminQuestion(
            spotId,
            ownerId,
            adminId,
            historyId,
            DateOnly.FromDateTime(createdAt.UtcDateTime),
            occupancyVersion,
            createdAt);
        await host.SeedAsync(services => services.GetRequiredService<IAdminQuestionRepository>().AddAsync(question));
        return question.Id;
    }
}
