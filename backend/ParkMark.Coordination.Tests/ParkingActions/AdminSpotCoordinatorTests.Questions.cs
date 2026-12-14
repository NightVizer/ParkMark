using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Освобождение с вопросом владельцу и ответ владельца «уберу» или «нет» (<see cref="IOccupancyCoordinator"/>);
/// самозакрытие вопросов о завершённом или сменившемся занятии.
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
        var push = Assert.Single(_host.PushesTo(occupant.Id));
        Assert.Equal(NotificationType.MoveRequested, push.Message.Type);
        Assert.Equal("/move-answer", push.Message.Url);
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
        Assert.Single(_host.PushesTo(occupant.Id));
        Assert.Single(await _host.GetAdminHistoryAsync());
    }

    /// <summary>
    /// Проверяет ответ «уберу»: место сразу свободно, владелец получает уведомление об освобождении, в истории
    /// SpotReleased от имени владельца, вопрос закрыт с ответом. Администратору уведомление об ответе не уходит
    /// (отложено).
    /// </summary>
    [Fact]
    public async Task OwnerWillMoveFreesSpotAndClosesQuestion()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(occupant.Id);
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);
        var questionId = (await _host.FindOpenAdminQuestionAsync(spotId))!.Id;
        _host.SetTime(Start.AddMinutes(7));

        var result = await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: true);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SyncResult.Accepted, result.Data!.Result);
        Assert.Equal(SpotStatus.Free, result.Data.Spot.Status);
        Assert.Equal(Start.AddMinutes(7), result.Data.ServerTime);
        Assert.False((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        Assert.Equal(
            [NotificationType.SpotReleased, NotificationType.MoveRequested],
            (await _host.NotificationsOfAsync(occupant.Id)).Select(notification => notification.Type));
        Assert.Equal(NotificationType.SpotReleased, _host.PushesTo(occupant.Id)[^1].Message.Type);
        var released = (await _host.GetHistoryByInitiatorAsync(occupant.Id))[0];
        Assert.Equal(HistoryActionType.SpotReleased, released.ActionType);
        Assert.Equal(Start.AddMinutes(7), released.CreatedAt);
        Assert.Equal(spotId, released.OccupancyDetails!.SpotId);
        Assert.Equal(SpotStatus.Occupied, released.OccupancyDetails.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Free, released.OccupancyDetails.NewSpotStatus);
        var question = await _host.FindAdminQuestionAsync(questionId);
        Assert.Equal(Start.AddMinutes(7), question!.ClosedAt);
        Assert.True(question.Answer);
        Assert.Null(await _host.FindOpenAdminQuestionAsync(spotId));
        Assert.Empty(await _host.NotificationsOfAsync(admin.Id));
        Assert.Empty(_host.PushesTo(admin.Id));
    }

    /// <summary>Проверяет, что ответ «уберу» завершает назначенную бронь места от имени владельца.</summary>
    [Fact]
    public async Task OwnerWillMoveCompletesAssignedBooking()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        await _host.ArriveAsync(user.Id, booking.Id);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        await _host.AnswerMoveRequestAsync(user.Id, spotId, willMove: true);

        var completed = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCompleted, completed.ActionType);
        Assert.Equal(user.Id, completed.InitiatorUserId);
    }

    /// <summary>
    /// Проверяет ответ «нет»: занятие сохраняется, вопрос закрыт с ответом, в историю ничего не пишется, новых
    /// уведомлений нет.
    /// </summary>
    [Fact]
    public async Task OwnerDeclinesKeepsOccupancyAndClosesQuestion()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);
        var questionId = (await _host.FindOpenAdminQuestionAsync(spotId))!.Id;
        var historyBefore = (await _host.GetHistoryByInitiatorAsync(occupant.Id)).Count;
        _host.SetTime(Start.AddMinutes(3));

        var result = await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: false);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Occupied, result.Data!.Spot.Status);
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        var question = await _host.FindAdminQuestionAsync(questionId);
        Assert.Equal(Start.AddMinutes(3), question!.ClosedAt);
        Assert.False(question.Answer);
        Assert.Equal(historyBefore, (await _host.GetHistoryByInitiatorAsync(occupant.Id)).Count);
        Assert.Single(await _host.GetAdminHistoryAsync());
        Assert.Single(await _host.NotificationsOfAsync(occupant.Id));
        Assert.Empty(await _host.NotificationsOfAsync(admin.Id));
    }

    /// <summary>Проверяет, что повторный (устаревший) ответ — <c>move_question_not_pending</c>.</summary>
    [Fact]
    public async Task RepeatedAnswerIsRefusedAsNotPending()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);
        await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: false);

        var result = await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: true);

        Assert.Equal(CoordinationErrorCodes.MoveQuestionNotPending, result.Error?.Code);
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
    }

    /// <summary>Проверяет, что ответ без вопроса — <c>move_question_not_pending</c>.</summary>
    [Fact]
    public async Task AnswerWithoutQuestionIsRefusedAsNotPending()
    {
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);

        var result = await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: true);

        Assert.Equal(CoordinationErrorCodes.MoveQuestionNotPending, result.Error?.Code);
    }

    /// <summary>
    /// Проверяет, что ответ не адресата вопроса — <c>not_your_spot</c>: место остаётся занятым владельцем, вопрос
    /// открыт.
    /// </summary>
    [Fact]
    public async Task AnswerByNonAddresseeIsRefusedAsNotYourSpot()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var stranger = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        var result = await _host.AnswerMoveRequestAsync(stranger.Id, spotId, willMove: true);

        Assert.Equal(CoordinationErrorCodes.NotYourSpot, result.Error?.Code);
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        Assert.NotNull(await _host.FindOpenAdminQuestionAsync(spotId));
    }

    /// <summary>Проверяет, что ответ о месте, которого нет, — <c>spot_not_found</c>.</summary>
    [Fact]
    public async Task AnswerAboutUnknownSpotIsRefusedAsSpotNotFound()
    {
        var occupant = await _host.RegisterAsync("EMP001");

        var result = await _host.AnswerMoveRequestAsync(occupant.Id, Guid.NewGuid(), willMove: true);

        Assert.Equal(CoordinationErrorCodes.SpotNotFound, result.Error?.Code);
    }

    /// <summary>
    /// Проверяет, что вопрос о завершённом занятии закрывается сам: владелец освободил место сам, вопрос закрыт без
    /// ответа, а после нового занятия того же места вопрос задаётся заново — новой записью и вторым уведомлением, и
    /// на него можно ответить.
    /// </summary>
    [Fact]
    public async Task QuestionAboutEndedOccupancyClosesItselfOnSpotChange()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        var first = await _host.AdminReleaseSpotAsync(admin.Id, spotId);
        var firstQuestionId = (await _host.FindOpenAdminQuestionAsync(spotId))!.Id;
        _host.SetTime(Start.AddMinutes(2));
        await _host.ReleaseAsync(occupant.Id, spotId);

        var closed = await _host.FindAdminQuestionAsync(firstQuestionId);
        Assert.Equal(Start.AddMinutes(2), closed!.ClosedAt);
        Assert.Null(closed.Answer);
        Assert.Equal(
            CoordinationErrorCodes.MoveQuestionNotPending,
            (await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: true)).Error?.Code);

        _host.SetTime(Start.AddMinutes(4));
        await _host.OccupyAsync(occupant.Id, spotId);
        var second = await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        Assert.True(second.Data!.OwnerNotified);
        Assert.NotEqual(first.Data!.HistoryId, second.Data.HistoryId);
        Assert.Equal(2, (await _host.NotificationsOfAsync(occupant.Id)).Count(n => n.Type == NotificationType.MoveRequested));
        Assert.Equal(Start.AddMinutes(4), (await _host.FindOpenAdminQuestionAsync(spotId))!.OccupancyVersion);
        Assert.Equal(
            ScenarioOutcome.Succeeded,
            (await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: true)).Outcome);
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
}
