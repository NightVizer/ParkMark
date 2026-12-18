using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Bookings;

/// <summary>
/// Напоминание о брони в проходе сроков (<see cref="IBookingCoordinator.ProcessDueDeadlinesAsync"/>): за 15 минут до
/// срока первого часа и до срока продления, только ждущей брони и одно на срок.
/// </summary>
public sealed partial class BookingCoordinatorTests
{
    /// <summary>Момент напоминания о сроке первого часа брони, созданной в начале теста.</summary>
    private static readonly DateTimeOffset FirstReminder = FirstDeadline.AddMinutes(-15);

    /// <summary>
    /// Проверяет, что за 15 минут до срока первого часа владелец получает напоминание с местным сроком и ссылкой на
    /// бронь, push уходит, а бронь не меняется; раньше этого момента напоминания нет.
    /// </summary>
    [Fact]
    public async Task ReminderComesQuarterHourBeforeFirstDeadline()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstReminder.AddMinutes(-1));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
        _host.SetTime(FirstReminder);

        var report = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        var reminder = Assert.Single(await _host.NotificationsOfAsync(user.Id));
        Assert.Equal(NotificationType.BookingReminder, reminder.Type);
        Assert.Equal("Бронь ждёт вас до 10:00", reminder.Title);
        Assert.Contains("продлить", reminder.Body, StringComparison.Ordinal);
        Assert.Equal(FirstReminder, reminder.CreatedAt);
        Assert.Equal(booking.Id, reminder.BookingId);
        await _host.ProcessDueRetriesAsync();
        var push = Assert.Single(_host.PushesTo(user.Id)).Message;
        Assert.Equal(NotificationType.BookingReminder, push.Type);
        Assert.Equal(FirstDeadline, push.ExpiresAt);
        var current = await _host.GetCurrentBookingAsync(user.Id);
        Assert.Equal(BookingStatus.Active, current!.Status);
        Assert.Equal(FirstDeadline, current.DeadlineAt);
    }

    /// <summary>Проверяет, что повторный проход «Запуска по времени» второго напоминания не даёт.</summary>
    [Fact]
    public async Task ReminderIsSentOncePerDeadline()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstReminder);
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(FirstReminder.AddMinutes(5));

        var report = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(0, 0, 0), report);
        Assert.Single(await _host.NotificationsOfAsync(user.Id));
    }

    /// <summary>
    /// Проверяет, что продлённой брони напоминают за 15 минут до срока продления, что потом она истечёт; одно
    /// напоминание на срок, даже если напоминание о первом сроке ещё не обрабатывалось.
    /// </summary>
    [Fact]
    public async Task ExtendedBookingIsRemindedThatItWillExpire()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(FirstDeadline.AddMinutes(2));
        var extended = await _host.ExtendBookingAsync(user.Id, booking.Id);
        var extendedUntil = extended.Data!.DeadlineAt!.Value;
        _host.SetTime(extendedUntil.AddMinutes(-15));

        await _host.ProcessDueDeadlinesAsync();

        var reminder = Assert.Single(
            await _host.NotificationsOfAsync(user.Id),
            notification => notification.Type == NotificationType.BookingReminder);
        Assert.Equal("Бронь ждёт вас до 11:02", reminder.Title);
        Assert.Contains("истечёт", reminder.Body, StringComparison.Ordinal);
        Assert.Equal(booking.Id, reminder.BookingId);
    }

    /// <summary>Проверяет, что сотрудник, который уже приехал или отменил бронь, напоминания не получает.</summary>
    [Fact]
    public async Task BookingThatNoLongerWaitsIsNotReminded()
    {
        var arrived = await _host.RegisterAsync("EMP001");
        var cancelled = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        await _host.AddSpotAsync();
        var arrivedBooking = await _host.CreateAcceptedBookingAsync(arrived.Id);
        var cancelledBooking = await _host.CreateAcceptedBookingAsync(cancelled.Id);
        await _host.ArriveAsync(arrived.Id, arrivedBooking.Id);
        await _host.CancelBookingAsync(cancelled.Id, cancelledBooking.Id);
        _host.SetTime(FirstReminder);

        var report = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(0, 0, 0), report);
        Assert.DoesNotContain(
            await _host.NotificationsOfAsync(arrived.Id),
            notification => notification.Type == NotificationType.BookingReminder);
        Assert.Empty(await _host.NotificationsOfAsync(cancelled.Id));
    }

    /// <summary>
    /// Проверяет, что напоминание, опоздавшее к сроку (отставание «Запуска по времени»), не приходит: в том же проходе
    /// срок предлагает продление, и владелец получает только предложение; напоминание больше не обрабатывается.
    /// </summary>
    [Fact]
    public async Task LateReminderIsNotSent()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline);

        var report = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        Assert.Equal(
            [NotificationType.BookingExtensionOffered],
            (await _host.NotificationsOfAsync(user.Id)).Select(notification => notification.Type));
        _host.SetTime(FirstDeadline.AddMinutes(1));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>
    /// Проверяет, что бронь, созданная у полуночи (до срока 15 минут или меньше), напоминания не получает.
    /// </summary>
    [Fact]
    public async Task BookingCreatedNearMidnightIsNotReminded()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        _host.SetTime(Midnight.AddMinutes(-10));
        await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Midnight.AddMinutes(-1));

        var report = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(0, 0, 0), report);
        Assert.Empty(await _host.NotificationsOfAsync(user.Id));
    }

    /// <summary>
    /// Проверяет, что продление у полуночи, после которого до срока 15 минут или меньше, напоминания не даёт.
    /// </summary>
    [Fact]
    public async Task ExtensionNearMidnightIsNotReminded()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddSpotAsync();
        _host.SetTime(Midnight.AddMinutes(-80));
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Midnight.AddMinutes(-20));
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(Midnight.AddMinutes(-14));
        var extended = await _host.ExtendBookingAsync(user.Id, booking.Id);
        _host.SetTime(Midnight.AddMinutes(-1));

        var report = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(Midnight, extended.Data!.DeadlineAt);
        Assert.Equal(new DueRunReport(0, 0, 0), report);
        Assert.DoesNotContain(
            await _host.NotificationsOfAsync(user.Id),
            notification => notification.Type == NotificationType.BookingReminder);
    }

    /// <summary>
    /// Проверяет, что упавшее задание напоминания журналируется событием <c>booking.reminder-failed</c>, откладывается
    /// и не мешает напоминанию исправной брони.
    /// </summary>
    [Fact]
    public async Task FailedReminderIsLoggedAndDoesNotBlockOthers()
    {
        var broken = await _host.RegisterAsync("EMP001");
        var user = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        var otherParking = await AddOtherParkingAsync(_host);
        var brokenBooking = await _host.AddBookingWithDeadlineAsync(
            broken.Id, FirstDeadline, parkingId: otherParking.Id);
        await _host.SeedAsync(services => services.GetRequiredService<ISchedulerRepository>()
            .AddAsync(ScheduledTrigger.ForBookingReminder(brokenBooking, FirstReminder.AddSeconds(-1))));
        await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstReminder);

        var first = await _host.ProcessDueDeadlinesAsync();
        var second = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(1, 0, 1), first);
        Assert.Equal(new DueRunReport(0, 0, 0), second);
        Assert.Equal(NotificationType.BookingReminder, Assert.Single(await _host.NotificationsOfAsync(user.Id)).Type);
        var failure = Assert.Single(_host.Log.Entries,
            entry => Equals(entry.Properties.GetValueOrDefault("EventCode"), "booking.reminder-failed"));
        Assert.Equal(LogLevel.Error, failure.Level);
        Assert.NotNull(failure.Properties.GetValueOrDefault("JobId"));
    }
}
