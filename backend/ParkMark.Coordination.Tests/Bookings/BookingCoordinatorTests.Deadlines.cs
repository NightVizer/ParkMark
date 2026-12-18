using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Bookings;

public sealed partial class BookingCoordinatorTests
{
    /// <summary>
    /// Проверяет срок первого часа: брони предлагается продление, срок стадии — конец окна ответа, в истории
    /// BookingExtensionOffered, а push с предложением уходит один раз и уже после фиксации.
    /// </summary>
    [Fact]
    public async Task FirstHourDeadlineOffersExtensionWithPushAfterCommit()
    {
        var user = await _host.RegisterAsync("EMP001");
        var endpoint = await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        var seenAtPush = new List<bool>();
        _host.Pushes.OnSend = async _ =>
            seenAtPush.Add((await _host.GetCurrentBookingAsync(user.Id))?.ExtensionOffered == true);
        _host.SetTime(FirstDeadline);

        var report = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        var current = await _host.GetCurrentBookingAsync(user.Id);
        Assert.Equal(BookingStatus.ExtensionOffered, current!.Status);
        Assert.True(current.ExtensionOffered);
        Assert.Equal(ReplyWindowEnd, current.DeadlineAt);
        Assert.Empty(_host.Pushes.Pushes);
        await _host.ProcessDueRetriesAsync();
        var push = Assert.Single(_host.Pushes.Pushes);
        Assert.Equal(user.Id, push.UserId);
        Assert.Equal(endpoint, push.Endpoint);
        Assert.Equal(NotificationType.BookingExtensionOffered, push.Message.Type);
        Assert.Equal(ReplyWindowEnd, push.Message.ExpiresAt);
        Assert.Contains("10:10", push.Message.Body, StringComparison.Ordinal);
        Assert.Equal([true], seenAtPush);
        var offered = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingExtensionOffered, offered.ActionType);
        Assert.Null(offered.InitiatorUserId);
        Assert.Equal(FirstDeadline, offered.CreatedAt);
        Assert.Equal(BookingStatus.Active, offered.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.ExtensionOffered, offered.BookingDetails.NewStatus);
    }

    /// <summary>
    /// Проверяет, что без ответа в окне ответа бронь истекает: текущей брони нет, в истории BookingExpired, владельцу
    /// уходит уведомление об окончании брони.
    /// </summary>
    [Fact]
    public async Task UnansweredOfferExpiresBookingAndNotifiesOwner()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        await _host.ProcessDueRetriesAsync();
        _host.SetTime(ReplyWindowEnd);

        var report = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        var expired = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingExpired, expired.ActionType);
        Assert.Equal(ReplyWindowEnd, expired.CreatedAt);
        Assert.Equal(BookingStatus.ExtensionOffered, expired.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.Expired, expired.BookingDetails.NewStatus);
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(
            [NotificationType.BookingExtensionOffered, NotificationType.BookingEnded],
            _host.PushesTo(user.Id).Select(push => push.Message.Type));
        Assert.Equal(new DueRunReport(0, 0, 0), await _host.ProcessDueDeadlinesAsync());
    }

    /// <summary>
    /// Проверяет, что в полночь парковки ожидающая бронь истекает, а не получает предложение продления: у брони,
    /// созданной за полчаса до полуночи, срок первого часа — полночь.
    /// </summary>
    [Fact]
    public async Task BookingDueAtMidnightExpiresWithoutOffer()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        await _host.AddSpotAsync();
        _host.SetTime(Midnight.AddMinutes(-30));
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(Midnight);

        var report = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        Assert.Null(await _host.GetCurrentBookingAsync(user.Id));
        Assert.Equal(HistoryActionType.BookingExpired, (await _host.GetBookingHistoryAsync(booking.Id))[^1].ActionType);
        await _host.ProcessDueRetriesAsync();
        Assert.Equal([NotificationType.BookingEnded], _host.PushesTo(user.Id).Select(push => push.Message.Type));
    }

    /// <summary>Проверяет, что истечение брони со скрытым закреплением отдаёт её место первой брони очереди.</summary>
    [Fact]
    public async Task ExpiringHeldBookingGivesSpotToQueue()
    {
        var holder = await _host.RegisterAsync("EMP001");
        var waiting = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(holder.Id);
        _host.SetTime(Start.AddMinutes(5));
        await _host.CreateAcceptedBookingAsync(waiting.Id);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(ReplyWindowEnd);

        await _host.ProcessDueDeadlinesAsync();

        Assert.Null(await _host.GetCurrentBookingAsync(holder.Id));
        Assert.False((await _host.GetCurrentBookingAsync(waiting.Id))!.IsVirtual);
    }

    /// <summary>
    /// Проверяет, что устаревший срок — задание брони, которая уже окончилась, — только помечается обработанным:
    /// ни истории, ни уведомлений, и при следующем запуске его уже нет.
    /// </summary>
    [Fact]
    public async Task StaleDeadlineIsOnlyMarkedHandled()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(user.Id);
        var bookingId = await _host.AddBookingWithDeadlineAsync(user.Id, FirstDeadline,
            booking => booking.Cancel(BookingEndReason.UserRequested, Start));
        _host.SetTime(FirstDeadline);

        var first = await _host.ProcessDueDeadlinesAsync();
        var second = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), first);
        Assert.Equal(new DueRunReport(0, 0, 0), second);
        Assert.Empty(await _host.GetBookingHistoryAsync(bookingId));
        Assert.Empty(_host.Pushes.Pushes);
    }

    /// <summary>Проверяет, что за один запуск обрабатывается не больше 100 наступивших сроков: остальные — в следующий.</summary>
    [Fact]
    public async Task DueDeadlinesAreProcessedInBatchesOfHundred()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.SeedAsync(async services =>
        {
            var bookings = services.GetRequiredService<IBookingRepository>();
            var scheduler = services.GetRequiredService<ISchedulerRepository>();
            for (var n = 0; n < 101; n++)
            {
                var booking = new Booking(user.Id, _host.ParkingId, Start);
                booking.Expire(Start);
                await bookings.AddAsync(booking);
                await scheduler.AddAsync(ScheduledTrigger.ForBookingDeadline(booking.Id, FirstDeadline));
            }
        });
        _host.SetTime(FirstDeadline);

        var first = await _host.ProcessDueDeadlinesAsync();
        var second = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(100, 0, 0), first);
        Assert.Equal(new DueRunReport(1, 0, 0), second);
    }

    /// <summary>
    /// Проверяет, что ошибка одного задания журналируется с идентификатором задания, не мешает остальным, а само
    /// задание остаётся ожидающим: следующий запуск его откладывает, а через минуту оно пробуется снова. Ошибку даёт
    /// бронь чужой парковки: её срок нельзя обработать на снимке парковки MVP.
    /// </summary>
    [Fact]
    public async Task FailedDeadlineIsLoggedAndRetriedAfterDelay()
    {
        var broken = await _host.RegisterAsync("EMP001");
        var user = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        var otherParking = await AddOtherParkingAsync(_host);
        await _host.AddBookingWithDeadlineAsync(broken.Id, FirstDeadline.AddSeconds(-1), parkingId: otherParking.Id);
        await _host.CreateAcceptedBookingAsync(user.Id);
        _host.SetTime(FirstDeadline);

        var first = await _host.ProcessDueDeadlinesAsync();
        var second = await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(FirstDeadline.AddMinutes(1));
        var afterDelay = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(1, 0, 1), first);
        Assert.Equal(new DueRunReport(0, 0, 0), second);
        Assert.Equal(new DueRunReport(0, 0, 1), afterDelay);
        Assert.True((await _host.GetCurrentBookingAsync(user.Id))!.ExtensionOffered);
        var failures = _host.Log.Entries
            .Where(e => Equals(e.Properties.GetValueOrDefault("EventCode"), "booking.deadline-failed"))
            .ToArray();
        Assert.Equal(2, failures.Length);
        Assert.All(failures, entry =>
        {
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.NotNull(entry.Properties.GetValueOrDefault("JobId"));
        });
    }

    /// <summary>
    /// Проверяет, что сломанные задания, которых не меньше размера пачки, не занимают каждую пачку (риск Р1): после
    /// неудачи они откладываются, и следующий запуск обрабатывает наступивший срок исправной брони.
    /// </summary>
    [Fact]
    public async Task BrokenDeadlinesDoNotCrowdOutDueOnes()
    {
        await using var host = await CoordinationTestHost.StartAsync(
            database, settings: new Dictionary<string, string?> { ["Coordination:DueBatchSize"] = "2" });
        var broken = await host.RegisterAsync("EMP001");
        var other = await host.RegisterAsync("EMP002");
        var user = await host.RegisterAsync("EMP003");
        await host.AddSpotAsync();
        var otherParking = await AddOtherParkingAsync(host);
        await host.AddBookingWithDeadlineAsync(broken.Id, FirstDeadline.AddSeconds(-2), parkingId: otherParking.Id);
        await host.AddBookingWithDeadlineAsync(other.Id, FirstDeadline.AddSeconds(-1), parkingId: otherParking.Id);
        await host.CreateAcceptedBookingAsync(user.Id);
        host.SetTime(FirstDeadline);

        var first = await host.ProcessDueDeadlinesAsync();
        var second = await host.ProcessDueDeadlinesAsync();

        // В первом проходе пачку сроков заняли сломанные задания; опоздавшее напоминание исправной брони закрыто без
        // уведомления.
        Assert.Equal(new DueRunReport(1, 0, 2), first);
        Assert.Equal(new DueRunReport(1, 0, 0), second);
        Assert.True((await host.GetCurrentBookingAsync(user.Id))!.ExtensionOffered);
    }

    /// <summary>
    /// Проверяет, что задание, падающее раз за разом, откладывается всё дольше: после второй неудачи — на две минуты,
    /// а не на одну.
    /// </summary>
    [Fact]
    public async Task RepeatedlyFailingDeadlineIsPostponedLonger()
    {
        var broken = await _host.RegisterAsync("EMP001");
        var otherParking = await AddOtherParkingAsync(_host);
        await _host.AddBookingWithDeadlineAsync(broken.Id, FirstDeadline, parkingId: otherParking.Id);
        _host.SetTime(FirstDeadline);
        await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(FirstDeadline.AddMinutes(1));
        await _host.ProcessDueDeadlinesAsync();

        _host.SetTime(FirstDeadline.AddMinutes(2));
        var beforeSecondDelay = await _host.ProcessDueDeadlinesAsync();
        _host.SetTime(FirstDeadline.AddMinutes(3));
        var afterSecondDelay = await _host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(0, 0, 0), beforeSecondDelay);
        Assert.Equal(new DueRunReport(0, 0, 1), afterSecondDelay);
    }

    private static async Task<Parking> AddOtherParkingAsync(CoordinationTestHost host)
    {
        var otherParking = new Parking("Другая парковка", "Europe/Moscow", "Ул. Другая, 2");
        await host.SeedAsync(services => services.GetRequiredService<IParkingRepository>().AddAsync(otherParking));
        return otherParking;
    }
}
