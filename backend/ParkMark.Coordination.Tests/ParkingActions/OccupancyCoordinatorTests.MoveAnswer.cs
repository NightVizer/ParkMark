using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Ответ владельца на вопрос администратора «уберу» или «нет» (<see cref="IOccupancyCoordinator.AnswerMoveRequestAsync"/>)
/// и самозакрытие вопроса о завершённом занятии при «Освободить».
/// </summary>
public sealed partial class OccupancyCoordinatorTests
{
    /// <summary>
    /// Проверяет ответ «уберу»: место сразу свободно, владелец получает уведомление об освобождении, в истории
    /// SpotReleased от имени владельца, вопрос закрыт с ответом. Задавший вопрос администратор получает ответ
    /// владельца со ссылкой на место и push.
    /// </summary>
    [Fact]
    public async Task OwnerWillMoveFreesSpotAndClosesQuestion()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(occupant.Id);
        await _host.AddPushSubscriptionAsync(admin.Id);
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
        await _host.ProcessDueRetriesAsync();
        Assert.Contains(_host.PushesTo(occupant.Id), push => push.Message.Type == NotificationType.SpotReleased);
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
        var answer = Assert.Single(await _host.NotificationsOfAsync(admin.Id));
        Assert.Equal(NotificationType.MoveAnswered, answer.Type);
        Assert.Equal("Владелец уберёт машину", answer.Title);
        Assert.Equal(Start.AddMinutes(7), answer.CreatedAt);
        Assert.Equal(spotId, answer.Spot?.SpotId);
        Assert.Null(answer.BookingId);
        Assert.Equal(NotificationType.MoveAnswered, Assert.Single(_host.PushesTo(admin.Id)).Message.Type);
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
    /// Проверяет ответ «нет»: занятие сохраняется, вопрос закрыт с ответом, в историю ничего не пишется, владельцу
    /// новых уведомлений нет, а задавший вопрос администратор получает ответ со ссылкой на место из записи вопроса.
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
        var answer = Assert.Single(await _host.NotificationsOfAsync(admin.Id));
        Assert.Equal(NotificationType.MoveAnswered, answer.Type);
        Assert.Equal("Владелец не уберёт машину", answer.Title);
        Assert.Equal(spotId, answer.Spot?.SpotId);
        Assert.Equal(SpotStatus.Occupied, answer.Spot!.Status);
    }

    /// <summary>
    /// Проверяет, что администратор, разжалованный после вопроса, об ответе не узнаёт: «уберу» освобождает место и
    /// сообщает только владельцу.
    /// </summary>
    [Fact]
    public async Task DemotedAdminIsNotToldTheAnswer()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);
        await _host.ExecuteSqlAsync(
            "UPDATE app_user SET role_id = (SELECT id FROM role WHERE name = 'Employee') WHERE id = @id",
            ("id", admin.Id));

        var result = await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: true);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Free, result.Data!.Spot.Status);
        Assert.Empty(await _host.NotificationsOfAsync(admin.Id));
        Assert.Contains(
            await _host.NotificationsOfAsync(occupant.Id),
            notification => notification.Type == NotificationType.SpotReleased);
    }

    /// <summary>
    /// Проверяет, что повторный ответ второго уведомления администратору не даёт: повтор отклонён как устаревший.
    /// </summary>
    [Fact]
    public async Task RepeatedAnswerDoesNotNotifyAdminTwice()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        await _host.AdminReleaseSpotAsync(admin.Id, spotId);
        await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: false);

        await _host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: false);

        Assert.Single(await _host.NotificationsOfAsync(admin.Id));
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
}
