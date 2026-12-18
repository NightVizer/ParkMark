using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Освобождение с вопросом владельцу: вопрос, его хранение, повтор и самозакрытие при действиях администратора. Ответ
/// владельца — в <see cref="OccupancyCoordinatorTests"/>, часть MoveAnswer.
/// </summary>
public sealed partial class AdminSpotCoordinatorTests
{
    /// <summary>
    /// Проверяет освобождение с вопросом: место остаётся занятым, владелец получает вопрос администратора с причиной и
    /// ссылкой на место, push ведёт на экран ответа; в ответе — признак, что вопрос ушёл, и ссылка на запись
    /// AdminCorrection, где затронут владелец, а статус места не изменился.
    /// </summary>
    [Fact]
    public async Task ReleasingWithQuestionAsksOwnerAndKeepsSpotOccupied()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(occupant.Id);
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);

        var result = await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.True(result.Data!.OwnerNotified);
        Assert.Equal(SpotStatus.Occupied, result.Data.Spot.Status);
        Assert.Equal(occupant.Id, result.Data.Spot.Occupant?.UserId);
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        var notification = await _host.SingleNotificationOfAsync(occupant.Id);
        Assert.Equal(NotificationType.MoveRequested, notification.Type);
        Assert.Equal(TestAdminActions.Reason, notification.Reason);
        Assert.Equal(spotId, notification.Spot?.SpotId);
        await _host.ProcessDueRetriesAsync();
        var push = Assert.Single(_host.PushesTo(occupant.Id));
        Assert.Equal(NotificationType.MoveRequested, push.Message.Type);
        Assert.Equal($"/notifications/{notification.Id:D}", push.Message.Url);
        var details = (await _host.GetHistoryEntryAsync(result.Data.HistoryId)).AdminDetails!;
        Assert.Equal(occupant.Id, details.AffectedUserId);
        Assert.Equal(SpotStatus.Occupied, details.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Occupied, details.NewSpotStatus);
    }

    /// <summary>
    /// Проверяет хранение вопроса администратора: место, владелец, администратор, парковочный день, версия занятия
    /// (момент занятия) и время создания; вопрос открыт и без ответа.
    /// </summary>
    [Fact]
    public async Task QuestionIsStoredWithOccupancyVersion()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        _host.SetTime(Start.AddMinutes(20));

        var result = await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        var question = await _host.FindOpenAdminQuestionAsync(spotId);
        Assert.NotNull(question);
        Assert.Equal(spotId, question.SpotId);
        Assert.Equal(occupant.Id, question.OwnerId);
        Assert.Equal(admin.Id, question.AdminId);
        Assert.Equal(new DateOnly(2026, 12, 14), question.ParkingDay);
        Assert.Equal(Start, question.OccupancyVersion);
        Assert.Equal(Start.AddMinutes(20), question.CreatedAt);
        Assert.Equal(result.Data!.HistoryId, question.HistoryId);
        Assert.Null(question.ClosedAt);
        Assert.Null(question.Answer);
    }

    /// <summary>
    /// Проверяет, что повтор освобождения с вопросом при открытом вопросе о том же занятии возвращает прежний вопрос:
    /// та же запись истории, признак вопроса, без второго уведомления и без новой записи.
    /// </summary>
    [Fact]
    public async Task RepeatedQuestionReturnsPreviousQuestionWithoutSecondNotification()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(occupant.Id);
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var first = await _host.AdminReleaseSpotAsync(admin.Id, spotId);
        _host.SetTime(Start.AddMinutes(5));

        var repeat = await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, repeat.Outcome);
        Assert.True(repeat.Data!.OwnerNotified);
        Assert.Equal(first.Data!.HistoryId, repeat.Data.HistoryId);
        Assert.Single(await _host.NotificationsOfAsync(occupant.Id));
        await _host.ProcessDueRetriesAsync();
        Assert.Single(_host.PushesTo(occupant.Id));
        Assert.Single(await _host.GetAdminHistoryAsync());
    }

    /// <summary>
    /// Проверяет, что освобождение без вопроса при открытом вопросе закрывает этот вопрос: ответ на него уже
    /// устарел.
    /// </summary>
    [Fact]
    public async Task ReleasingWithoutAskingClosesOpenQuestion()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        await _host.AdminReleaseSpotAsync(admin.Id, spotId, doNotAskOwner: true);

        Assert.Null(await _host.FindOpenAdminQuestionAsync(spotId));
        Assert.Equal(
            CoordinationErrorCodes.MoveQuestionNotPending,
            (await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: false)).Error?.Code);
    }

    /// <summary>Проверяет, что «Освободить все» закрывает открытый вопрос о снятом занятии: ответ на него устарел.</summary>
    [Fact]
    public async Task ReleasingAllClosesOpenQuestion()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);
        var questionId = (await _host.FindOpenAdminQuestionAsync(spotId))!.Id;
        _host.SetTime(Start.AddMinutes(6));

        await _host.ReleaseAllAsync(admin.Id);

        var question = await _host.FindAdminQuestionAsync(questionId);
        Assert.Equal(Start.AddMinutes(6), question!.ClosedAt);
        Assert.Null(question.Answer);
        Assert.Equal(
            CoordinationErrorCodes.MoveQuestionNotPending,
            (await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: true)).Error?.Code);
    }

    /// <summary>
    /// Проверяет, что открытый вопрос о прежнем занятии, оставшийся в БД, не мешает спросить о текущем: прежний
    /// закрывается без ответа, новый задаётся в той же транзакции, владелец получает вопрос. Такое состояние сценарием
    /// не создать (каждое изменение места закрывает устаревшие вопросы), поэтому прежний вопрос кладётся через
    /// репозиторий.
    /// </summary>
    [Fact]
    public async Task OpenQuestionAboutPreviousOccupancyIsReplacedByNewQuestion()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var staleId = await _host.AddAdminQuestionAsync(
            spotId, occupant.Id, admin.Id, occupancyVersion: Start.AddHours(-2), createdAt: Start.AddHours(-1));
        _host.SetTime(Start.AddMinutes(5));

        var result = await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.True(result.Data!.OwnerNotified);
        var stale = await _host.FindAdminQuestionAsync(staleId);
        Assert.Equal(Start.AddMinutes(5), stale!.ClosedAt);
        Assert.Null(stale.Answer);
        var current = await _host.FindOpenAdminQuestionAsync(spotId);
        Assert.Equal(Start, current!.OccupancyVersion);
        Assert.Equal(NotificationType.MoveRequested, (await _host.SingleNotificationOfAsync(occupant.Id)).Type);
    }
}
