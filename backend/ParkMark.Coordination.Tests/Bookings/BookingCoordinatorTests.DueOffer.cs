using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.Bookings;

/// <summary>
/// Команда по брони в открытом окне ответа, пока задание срока ещё не предложило продление (риск Р14): наступившее
/// предложение сохраняется в истории перед командой, но push с предложением не уходит — сотрудник уже действует.
/// Задание срока, пришедшее позже, ничего не меняет.
/// </summary>
public sealed partial class BookingCoordinatorTests
{
    /// <summary>
    /// Проверяет, что «Я приехал» после срока первого часа, до задания срока, сохраняет наступившее предложение и
    /// назначение: история «создана → предложено продление → назначена», push нет.
    /// </summary>
    [Fact]
    public async Task ArrivingInReplyWindowBeforeDeadlineJobSavesDueOffer()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline.AddMinutes(3));

        var result = await _host.ArriveAsync(user.Id, booking.Id);
        var lateJob = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(new DueRunReport(0, 0, 0), lateJob);
        var history = await _host.GetBookingHistoryAsync(booking.Id);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExtensionOffered, HistoryActionType.BookingAssigned],
            history.Select(entry => entry.ActionType));
        Assert.Equal(BookingStatus.ExtensionOffered, history[2].BookingDetails!.PreviousStatus);
        Assert.Empty(_host.PushesTo(user.Id));
    }

    /// <summary>
    /// Проверяет, что отмена после срока первого часа, до задания срока, сохраняет наступившее предложение и отмену:
    /// история «создана → предложено продление → отменена», push нет.
    /// </summary>
    [Fact]
    public async Task CancellingInReplyWindowBeforeDeadlineJobSavesDueOffer()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline.AddMinutes(3));

        var result = await _host.CancelBookingAsync(user.Id, booking.Id);
        var lateJob = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(new DueRunReport(0, 0, 0), lateJob);
        var history = await _host.GetBookingHistoryAsync(booking.Id);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExtensionOffered, HistoryActionType.BookingCancelled],
            history.Select(entry => entry.ActionType));
        Assert.Equal(user.Id, history[2].InitiatorUserId);
        Assert.Equal(BookingStatus.ExtensionOffered, history[2].BookingDetails!.PreviousStatus);
        Assert.Empty(_host.PushesTo(user.Id));
    }

    /// <summary>
    /// Проверяет, что «Занял» при своей брони в открытом окне ответа, до задания срока, тоже сохраняет наступившее
    /// предложение перед отменой брони, без push.
    /// </summary>
    [Fact]
    public async Task OccupyingWithOwnBookingInReplyWindowBeforeDeadlineJobSavesDueOffer()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline.AddMinutes(3));

        var result = await _host.OccupyAsync(user.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            [HistoryActionType.BookingCreated, HistoryActionType.BookingExtensionOffered, HistoryActionType.BookingCancelled],
            (await _host.GetBookingHistoryAsync(booking.Id)).Select(entry => entry.ActionType));
        Assert.Empty(_host.PushesTo(user.Id));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }
}
