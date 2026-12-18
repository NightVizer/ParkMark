using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Bookings;

public sealed partial class BookingCoordinatorTests
{
    /// <summary>
    /// Проверяет, что отмена завершает бронь без уведомления: текущей брони больше нет, в истории BookingCancelled,
    /// а срок отменённой брони уже ничего не обрабатывает.
    /// </summary>
    [Fact]
    public async Task CancellingBookingEndsItWithoutNotification()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Start.AddMinutes(20));

        var result = await _host.CancelBookingAsync(user.Id, booking.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        var cancelled = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCancelled, cancelled.ActionType);
        Assert.Equal(user.Id, cancelled.InitiatorUserId);
        Assert.Equal(Start.AddMinutes(20), cancelled.CreatedAt);
        Assert.Equal(BookingStatus.Active, cancelled.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.Cancelled, cancelled.BookingDetails.NewStatus);
        _host.SetTime(FirstDeadline);
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
        Assert.Empty(_host.Pushes.Pushes);
    }

    /// <summary>Проверяет, что повторная отмена — успех без второй записи истории.</summary>
    [Fact]
    public async Task RepeatedCancelSucceedsWithoutSecondRecord()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        await _host.CancelBookingAsync(user.Id, booking.Id);

        var repeated = await _host.CancelBookingAsync(user.Id, booking.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, repeated.Outcome);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingCancelled],
            (await _host.GetBookingHistoryAsync(booking.Id)).Select(entry => entry.ActionType));
    }

    /// <summary>
    /// Проверяет, что отмена брони, истёкшей к этому моменту (окно ответа закрыто), — успех: сохраняется истечение,
    /// а не отмена, и владельцу уходит уведомление об истечении.
    /// </summary>
    [Fact]
    public async Task CancellingAlreadyExpiredBookingSucceedsAndSavesExpiry()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        await _host.ProcessDueRetriesAsync();
        _host.SetTime(ReplyWindowEnd);

        var result = await _host.CancelBookingAsync(user.Id, booking.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExtensionOffered, HistoryActionType.BookingExpired],
            (await _host.GetBookingHistoryAsync(booking.Id)).Select(entry => entry.ActionType));
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(
            [NotificationType.BookingExtensionOffered, NotificationType.BookingEnded],
            _host.PushesTo(user.Id).Select(push => push.Message.Type));
    }

    /// <summary>Проверяет, что чужую и неизвестную бронь отменить нельзя: <c>booking_not_found</c>.</summary>
    [Fact]
    public async Task CancellingForeignOrUnknownBookingIsBookingNotFound()
    {
        var owner = await _host.RegisterAsync("EMP001");
        var stranger = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(owner.Id);

        var foreign = await _host.CancelBookingAsync(stranger.Id, booking.Id);
        var unknown = await _host.CancelBookingAsync(owner.Id, Guid.NewGuid());

        Assert.Equal(CoordinationErrorCodes.BookingNotFound, foreign.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.BookingNotFound, unknown.Error?.Code);
        Assert.Equal(booking.Id, (await _host.GetCurrentBookingAsync(owner.Id))?.Id);
    }

    /// <summary>
    /// Проверяет, что место отменённой брони со скрытым закреплением получает первая бронь виртуальной очереди,
    /// а следующая остаётся в очереди.
    /// </summary>
    [Fact]
    public async Task CancellingHeldBookingGivesSpotToFirstVirtualBooking()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var first = await _host.RegisterAsync("EMP002");
        var second = await _host.RegisterAsync("EMP003");
        await _host.AddSpotAsync();
        var held = await _host.CreateAcceptedBookingAsync(holder.Id);
        _host.SetTime(Start.AddMinutes(1));
        await _host.CreateAcceptedBookingAsync(first.Id);
        _host.SetTime(Start.AddMinutes(2));
        await _host.CreateAcceptedBookingAsync(second.Id);

        await _host.CancelBookingAsync(holder.Id, held.Id);

        var promoted = await _host.GetCurrentBookingAsync(first.Id);
        Assert.False(promoted!.IsVirtual);
        Assert.Null(promoted.AlternativeAddress);
        Assert.True((await _host.GetCurrentBookingAsync(second.Id))!.IsVirtual);
    }
}
