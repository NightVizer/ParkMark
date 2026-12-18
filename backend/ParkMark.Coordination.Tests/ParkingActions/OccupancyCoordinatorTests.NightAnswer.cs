using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;
using static ParkMark.Coordination.Tests.Infrastructure.TestNightActions;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Ответ владельца на ночной вопрос (<see cref="IOccupancyCoordinator.AnswerNightCheckAsync"/>): «ещё здесь» продлевает
/// занятие на следующий день, «уехал» освобождает место; устаревший и чужой ответ отклоняются.
/// </summary>
public sealed partial class OccupancyCoordinatorTests
{
    /// <summary>
    /// Проверяет ответ «ещё здесь»: место снова занято тем же сотрудником, в истории NightConfirmed от имени владельца,
    /// новых уведомлений нет, карта получает сигнал. В следующую полночь занятие спрашивается снова.
    /// </summary>
    [Fact]
    public async Task StillHereExtendsOccupancyAndClearsMark()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await QuestionAtFirstMidnightAsync(user.Id, spotId);
        var signalsBefore = _host.MapUpdates.Updates.Count;
        _host.SetTime(FirstMidnight.AddHours(9));

        var result = await _host.AnswerNightCheckAsync(user.Id, spotId, stillHere: true);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SyncResult.Accepted, result.Data!.Result);
        Assert.Equal(SpotStatus.Occupied, result.Data.Spot.Status);
        Assert.Equal(FirstMidnight.AddHours(9), result.Data.ServerTime);
        var spot = await _host.GetSpotAsync(user.Id, spotId);
        Assert.Equal(SpotStatus.Occupied, spot.Status);
        Assert.True(spot.IsMine);
        var confirmed = (await _host.GetNightHistoryAsync(spotId))[^1];
        Assert.Equal(HistoryActionType.NightConfirmed, confirmed.ActionType);
        Assert.Equal(user.Id, confirmed.InitiatorUserId);
        Assert.Equal(FirstMidnight.AddHours(9), confirmed.CreatedAt);
        Assert.Equal(SpotStatus.Questioned, confirmed.OccupancyDetails!.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Occupied, confirmed.OccupancyDetails.NewSpotStatus);
        Assert.Single(await _host.NotificationsOfAsync(user.Id));
        Assert.Equal([spotId], Assert.Single(_host.MapUpdates.Updates.Skip(signalsBefore)).SpotIds);

        _host.SetTime(FirstMidnight.AddDays(1));
        await _host.ProcessDueMidnightsAsync();

        Assert.Equal(SpotStatus.Questioned, (await _host.GetSpotAsync(user.Id, spotId)).Status);
        Assert.Equal(2, (await _host.NotificationsOfAsync(user.Id)).Count);
    }

    /// <summary>
    /// Проверяет ответ «уехал»: место свободно, в истории SpotReleased от имени владельца, владельцу уходит итог ответа.
    /// </summary>
    [Fact]
    public async Task LeftFreesSpotAndNotifiesOwner()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var spotId = await _host.AddSpotAsync();
        await QuestionAtFirstMidnightAsync(user.Id, spotId);
        _host.SetTime(FirstMidnight.AddHours(8));

        var result = await _host.AnswerNightCheckAsync(user.Id, spotId, stillHere: false);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Free, result.Data!.Spot.Status);
        var spot = await _host.GetSpotAsync(user.Id, spotId);
        Assert.Equal(SpotStatus.Free, spot.Status);
        Assert.False(spot.IsMine);
        var released = (await _host.GetHistoryByInitiatorAsync(user.Id))[0];
        Assert.Equal(HistoryActionType.SpotReleased, released.ActionType);
        Assert.Equal(FirstMidnight.AddHours(8), released.CreatedAt);
        Assert.Equal(spotId, released.OccupancyDetails!.SpotId);
        Assert.Equal(SpotStatus.Questioned, released.OccupancyDetails.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Free, released.OccupancyDetails.NewSpotStatus);
        Assert.Equal(
            [NotificationType.SpotReleased, NotificationType.NightConfirmationRequested],
            (await _host.NotificationsOfAsync(user.Id)).Select(notification => notification.Type));
        await _host.ProcessDueRetriesAsync();
        Assert.Contains(_host.PushesTo(user.Id), push => push.Message.Type == NotificationType.SpotReleased);
    }

    /// <summary>
    /// Проверяет, что ответ «уехал» завершает назначенную бронь места от имени владельца, а освободившееся место
    /// получает бронь из виртуальной очереди.
    /// </summary>
    [Fact]
    public async Task LeftCompletesAssignedBookingAndAdvancesQueue()
    {
        var owner = await _host.RegisterAsync("EMP001");
        var holder = await _host.RegisterAsync("EMP002");
        var waiting = await _host.RegisterAsync("EMP003");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(owner.Id);
        await _host.ArriveAsync(owner.Id, booking.Id);
        await _host.AddSpotAsync();
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight.AddHours(8));
        await _host.CreateAcceptedBookingAsync(holder.Id);
        await _host.CreateAcceptedBookingAsync(waiting.Id);
        Assert.True((await _host.GetCurrentBookingAsync(waiting.Id))!.IsVirtual);
        _host.SetTime(FirstMidnight.AddHours(8).AddMinutes(5));

        await _host.AnswerNightCheckAsync(owner.Id, spotId, stillHere: false);

        var completed = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCompleted, completed.ActionType);
        Assert.Equal(owner.Id, completed.InitiatorUserId);
        Assert.False((await _host.GetCurrentBookingAsync(waiting.Id))!.IsVirtual);
    }

    /// <summary>
    /// Проверяет, что ответить можно и после смены даты, пока то же занятие «под вопросом»: следующая полночь уже
    /// наступила, а вопрос не обработан заново.
    /// </summary>
    [Fact]
    public async Task AnswerIsAcceptedAfterDateChangeWhileStillQuestioned()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await QuestionAtFirstMidnightAsync(user.Id, spotId);
        _host.SetTime(FirstMidnight.AddDays(1).AddHours(2));

        var result = await _host.AnswerNightCheckAsync(user.Id, spotId, stillHere: true);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Occupied, (await _host.GetSpotAsync(user.Id, spotId)).Status);
    }

    /// <summary>Проверяет, что повторный (устаревший) ответ — <c>night_check_not_pending</c>, и место не меняется.</summary>
    [Fact]
    public async Task RepeatedNightAnswerIsRefusedAsNotPending()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await QuestionAtFirstMidnightAsync(user.Id, spotId);
        _host.SetTime(FirstMidnight.AddHours(8));
        await _host.AnswerNightCheckAsync(user.Id, spotId, stillHere: true);

        var result = await _host.AnswerNightCheckAsync(user.Id, spotId, stillHere: false);

        Assert.Equal(CoordinationErrorCodes.NightCheckNotPending, result.Error?.Code);
        Assert.Equal(SpotStatus.Occupied, (await _host.GetSpotAsync(user.Id, spotId)).Status);
        Assert.Single(await _host.GetHistoryByInitiatorAsync(user.Id), entry => entry.ActionType == HistoryActionType.NightConfirmed);
    }

    /// <summary>Проверяет, что ответ без вопроса — на занятое, но не спрошенное место — <c>night_check_not_pending</c>.</summary>
    [Fact]
    public async Task NightAnswerWithoutQuestionIsRefusedAsNotPending()
    {
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(user.Id, spotId);

        var result = await _host.AnswerNightCheckAsync(user.Id, spotId, stillHere: false);

        Assert.Equal(CoordinationErrorCodes.NightCheckNotPending, result.Error?.Code);
        Assert.True((await _host.GetSpotAsync(user.Id, spotId)).IsMine);
    }

    /// <summary>Проверяет, что ответ не владельца — <c>not_your_spot</c>, и место остаётся «под вопросом».</summary>
    [Fact]
    public async Task NightAnswerOfAnotherUserIsRefusedAsNotYourSpot()
    {
        var owner = await _host.RegisterAsync("EMP001");
        var stranger = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await QuestionAtFirstMidnightAsync(owner.Id, spotId);
        _host.SetTime(FirstMidnight.AddHours(8));

        var result = await _host.AnswerNightCheckAsync(stranger.Id, spotId, stillHere: false);

        Assert.Equal(CoordinationErrorCodes.NotYourSpot, result.Error?.Code);
        Assert.Equal(SpotStatus.Questioned, (await _host.GetSpotAsync(owner.Id, spotId)).Status);
    }

    /// <summary>Проверяет, что ответ о несуществующем месте — <c>spot_not_found</c>.</summary>
    [Fact]
    public async Task NightAnswerAboutUnknownSpotIsRefused()
    {
        var user = await _host.RegisterAsync("EMP001");

        var result = await _host.AnswerNightCheckAsync(user.Id, Guid.NewGuid(), stillHere: true);

        Assert.Equal(CoordinationErrorCodes.SpotNotFound, result.Error?.Code);
    }

    /// <summary>Занимает место сотрудником в начале теста и проводит первую полночь: место «под вопросом».</summary>
    private async Task QuestionAtFirstMidnightAsync(Guid userId, Guid spotId)
    {
        await _host.OccupyAsync(userId, spotId);
        await _host.ProcessDueMidnightsAsync();
        _host.SetTime(FirstMidnight);
        await _host.ProcessDueMidnightsAsync();
    }
}
