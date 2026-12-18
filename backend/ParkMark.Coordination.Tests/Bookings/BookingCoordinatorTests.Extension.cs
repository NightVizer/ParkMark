using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Bookings;

public sealed partial class BookingCoordinatorTests
{
    /// <summary>
    /// Проверяет продление в окне ответа: бронь снова активна и ждёт ещё час от ответа; в истории BookingExtended;
    /// уведомления о продлении нет.
    /// </summary>
    [Fact]
    public async Task ExtendingInReplyWindowWaitsOneHourFromReply()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await OfferExtensionAsync(user.Id);
        var repliedAt = FirstDeadline.AddMinutes(5);
        _host.SetTime(repliedAt);

        var result = await _host.ExtendBookingAsync(user.Id, booking.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(BookingStatus.Active, result.Data!.Status);
        Assert.False(result.Data.ExtensionOffered);
        Assert.Equal(repliedAt.AddHours(1), result.Data.DeadlineAt);
        Assert.Equal(result.Data, await _host.GetCurrentBookingAsync(user.Id));
        var extended = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingExtended, extended.ActionType);
        Assert.Equal(user.Id, extended.InitiatorUserId);
        Assert.Equal(BookingStatus.ExtensionOffered, extended.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.Active, extended.BookingDetails.NewStatus);
        Assert.Equal([NotificationType.BookingExtensionOffered], _host.PushesTo(user.Id).Select(p => p.Message.Type));
    }

    /// <summary>
    /// Проверяет, что прежнее задание срока снято продлением: конец окна ответа ничего не обрабатывает, а продлённая
    /// бронь истекает в срок продления без нового предложения.
    /// </summary>
    [Fact]
    public async Task ExtendedBookingExpiresAtExtensionDeadlineWithoutNewOffer()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var booking = await OfferExtensionAsync(user.Id);
        var repliedAt = FirstDeadline.AddMinutes(5);
        _host.SetTime(repliedAt);
        await _host.ExtendBookingAsync(user.Id, booking.Id);

        _host.SetTime(ReplyWindowEnd);
        var atOldDeadline = await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(repliedAt.AddHours(1));
        var atExtensionDeadline = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(0, 0, 0), atOldDeadline);
        Assert.Equal(new DueRunReport(1, 0, 0), atExtensionDeadline);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        Assert.Equal(HistoryActionType.BookingExpired, (await _host.GetBookingHistoryAsync(booking.Id))[^1].ActionType);
    }

    /// <summary>Проверяет, что продление не уходит дальше полуночи парковки.</summary>
    [Fact]
    public async Task ExtensionIsCappedAtParkingMidnight()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var createdAt = Midnight.AddMinutes(-90);
        _host.SetTime(createdAt);
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(createdAt.AddHours(1));
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(createdAt.AddHours(1).AddMinutes(5));

        var result = await _host.ExtendBookingAsync(user.Id, booking.Id);

        Assert.Equal(Midnight, result.Data!.DeadlineAt);
    }

    /// <summary>Проверяет, что продлить бронь до предложения нельзя: <c>extension_not_offered</c>, push не уходит.</summary>
    [Fact]
    public async Task ExtendingBeforeOfferIsRefusedAsExtensionNotOffered()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);

        var result = await _host.ExtendBookingAsync(user.Id, booking.Id);

        Assert.Equal(CoordinationErrorCodes.ExtensionNotOffered, result.Error?.Code);
        Assert.Equal(booking, await _host.GetCurrentBookingAsync(user.Id));
        Assert.Empty(_host.Pushes.Pushes);
    }

    /// <summary>
    /// Проверяет продление, когда срок первого часа прошёл, а задание срока ещё не выполнено («Запуск по времени»
    /// отстал, Р2). Продление проходит:
    /// в истории наступившее предложение и продление, push с предложением не уходит — сотрудник уже ответил. Задание
    /// срока, пришедшее позже, ничего не меняет и уведомлений не шлёт.
    /// </summary>
    [Fact]
    public async Task ExtendingAfterFirstDeadlineBeforeDeadlineJobSucceeds()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        var repliedAt = FirstDeadline.AddMinutes(2);
        _host.SetTime(repliedAt);

        var result = await _host.ExtendBookingAsync(user.Id, booking.Id);
        var lateJob = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(BookingStatus.Active, result.Data!.Status);
        Assert.Equal(repliedAt.AddHours(1), result.Data.DeadlineAt);
        Assert.Equal(new DueRunReport(0, 0, 0), lateJob);
        Assert.Equal(result.Data, await _host.GetCurrentBookingAsync(user.Id));
        var history = await _host.GetBookingHistoryAsync(booking.Id);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExtensionOffered, HistoryActionType.BookingExtended],
            history.Select(entry => entry.ActionType));
        Assert.Null(history[1].InitiatorUserId);
        Assert.Equal(BookingStatus.Active, history[1].BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.ExtensionOffered, history[1].BookingDetails!.NewStatus);
        Assert.Equal(user.Id, history[2].InitiatorUserId);
        Assert.Empty(_host.PushesTo(user.Id));

        _host.SetTime(repliedAt.AddHours(1));
        Assert.Equal(new DueRunReport(1, 0, 0), await _host.ProcessDueDeadlinesAsync());
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
    }

    /// <summary>
    /// Проверяет, что окно ответа отсчитывается от срока первого часа, а не от момента, когда задание срока догонит
    /// время (Р2): задание не выполнено, окно тоже прошло — команда видит истечение, как прежде.
    /// </summary>
    [Fact]
    public async Task ExtendingAfterReplyWindowBeforeDeadlineJobSavesExpiry()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.ExtendBookingAsync(user.Id, booking.Id);

        Assert.Equal(CoordinationErrorCodes.BookingNotActive, result.Error?.Code);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExpired],
            (await _host.GetBookingHistoryAsync(booking.Id)).Select(entry => entry.ActionType));
        await _host.ProcessDueRetriesAsync();
        Assert.Equal([NotificationType.BookingEnded], _host.PushesTo(user.Id).Select(push => push.Message.Type));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>Проверяет, что второй раз продлить бронь нельзя: <c>extension_already_used</c>.</summary>
    [Fact]
    public async Task ExtendingTwiceIsRefusedAsExtensionAlreadyUsed()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var booking = await OfferExtensionAsync(user.Id);
        _host.SetTime(FirstDeadline.AddMinutes(5));
        await _host.ExtendBookingAsync(user.Id, booking.Id);

        var result = await _host.ExtendBookingAsync(user.Id, booking.Id);

        Assert.Equal(CoordinationErrorCodes.ExtensionAlreadyUsed, result.Error?.Code);
    }

    /// <summary>
    /// Проверяет команду после наступившего срока: продление после конца окна ответа сохраняет истечение брони
    /// с уведомлением и отвечает <c>booking_not_active</c>; повтор — тот же ответ без новых записей.
    /// </summary>
    [Fact]
    public async Task ExtendingAfterReplyWindowSavesExpiryAndAnswersBookingNotActive()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await OfferExtensionAsync(user.Id);
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.ExtendBookingAsync(user.Id, booking.Id);
        var repeated = await _host.ExtendBookingAsync(user.Id, booking.Id);

        Assert.Equal(CoordinationErrorCodes.BookingNotActive, result.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.BookingNotActive, repeated.Error?.Code);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExtensionOffered, HistoryActionType.BookingExpired],
            (await _host.GetBookingHistoryAsync(booking.Id)).Select(entry => entry.ActionType));
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(
            [NotificationType.BookingExtensionOffered, NotificationType.BookingEnded],
            _host.PushesTo(user.Id).Select(push => push.Message.Type));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>Проверяет, что чужую бронь продлить нельзя: <c>booking_not_found</c>.</summary>
    [Fact]
    public async Task ExtendingForeignBookingIsBookingNotFound()
    {
        var owner = await _host.RegisterAsync("EMP001");
        var stranger = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        var booking = await OfferExtensionAsync(owner.Id);

        var result = await _host.ExtendBookingAsync(stranger.Id, booking.Id);

        Assert.Equal(CoordinationErrorCodes.BookingNotFound, result.Error?.Code);
        Assert.True((await _host.GetCurrentBookingAsync(owner.Id))!.ExtensionOffered);
    }

    /// <summary>Создаёт бронь в начале теста и доводит её до предложения продления в срок первого часа.</summary>
    private async Task<Coordination.Bookings.BookingView> OfferExtensionAsync(Guid userId)
    {
        var booking = await _host.CreateAcceptedBookingAsync(userId);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        await _host.ProcessDueRetriesAsync();
        return booking;
    }
}
