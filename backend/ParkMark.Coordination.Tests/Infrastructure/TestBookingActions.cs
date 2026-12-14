using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Bookings;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>Бронь через настоящий координатор, каждый вызов — в своей области DI.</summary>
public static class TestBookingActions
{
    /// <summary>Создаёт бронь.</summary>
    public static Task<ScenarioResult<BookingView>> CreateBookingAsync(this CoordinationTestHost host, Guid userId) =>
        host.CallAsync<IBookingCoordinator, ScenarioResult<BookingView>>(
            bookings => bookings.CreateAsync(userId, CancellationToken.None));

    /// <summary>Создаёт бронь, которая должна быть принята, и возвращает её.</summary>
    public static async Task<BookingView> CreateAcceptedBookingAsync(this CoordinationTestHost host, Guid userId)
    {
        var result = await host.CreateBookingAsync(userId);
        return result.Data ?? throw new InvalidOperationException($"Бронь в тесте отклонена: {result.Error?.Code}.");
    }

    /// <summary>Текущая бронь пользователя или <see langword="null"/>.</summary>
    public static Task<BookingView?> GetCurrentBookingAsync(this CoordinationTestHost host, Guid userId) =>
        host.CallAsync<IBookingCoordinator, BookingView?>(
            bookings => bookings.GetCurrentAsync(userId, CancellationToken.None));

    /// <summary>Продлевает бронь.</summary>
    public static Task<ScenarioResult<BookingView>> ExtendBookingAsync(
        this CoordinationTestHost host,
        Guid userId,
        Guid bookingId) =>
        host.CallAsync<IBookingCoordinator, ScenarioResult<BookingView>>(
            bookings => bookings.ExtendAsync(userId, bookingId, CancellationToken.None));

    /// <summary>Отменяет бронь.</summary>
    public static Task<ScenarioResult> CancelBookingAsync(this CoordinationTestHost host, Guid userId, Guid bookingId) =>
        host.CallAsync<IBookingCoordinator, ScenarioResult>(
            bookings => bookings.CancelAsync(userId, bookingId, CancellationToken.None));

    /// <summary>Обрабатывает наступившие сроки броней, как «Запуск по времени».</summary>
    public static Task<DueRunReport> ProcessDueDeadlinesAsync(this CoordinationTestHost host) =>
        host.CallAsync<IBookingCoordinator, DueRunReport>(
            bookings => bookings.ProcessDueDeadlinesAsync(CancellationToken.None));

    /// <summary>Переводит время теста на момент <paramref name="at"/>.</summary>
    public static void SetTime(this CoordinationTestHost host, DateTimeOffset at) => host.Time.SetUtcNow(at);

    /// <summary>
    /// Подписывает устройство пользователя на push через публичный репозиторий: сценарий подписки появится в тикете
    /// 05. Возвращает адрес доставки.
    /// </summary>
    public static async Task<string> AddPushSubscriptionAsync(this CoordinationTestHost host, Guid userId)
    {
        var endpoint = $"https://push.example/{Guid.NewGuid():N}";
        await host.SeedAsync(services => services.GetRequiredService<IPushSubscriptionRepository>().AddAsync(
            new PushSubscription(userId, endpoint, "p256dh-key", "auth-key", CoordinationTestHost.StartTime.AddDays(-1))));
        return endpoint;
    }

    /// <summary>Push, ушедшие пользователю, в порядке отправки.</summary>
    public static IReadOnlyList<RecordedPush> PushesTo(this CoordinationTestHost host, Guid userId) =>
        host.Pushes.Pushes.Where(push => push.UserId == userId).ToArray();

    /// <summary>
    /// Записи истории о брони — в том числе системные, без инициатора, — по времени. Истории не видно через
    /// координацию до тикета 10, поэтому тест читает её через публичный репозиторий (решение пользователя 14.12.2026).
    /// </summary>
    public static async Task<IReadOnlyList<HistoryEntry>> GetBookingHistoryAsync(
        this CoordinationTestHost host,
        Guid bookingId)
    {
        await using var scope = host.CreateScope();
        var page = await scope.ServiceProvider.GetRequiredService<IHistoryRepository>()
            .GetByDetailsKindAsync(HistoryDetailKind.Booking, cursor: null, limit: 1000);
        return page.Items
            .Where(entry => entry.BookingDetails?.BookingId == bookingId)
            .OrderBy(entry => entry.CreatedAt)
            .ThenBy(entry => (int)entry.ActionType)
            .ToArray();
    }

    /// <summary>Отказы в создании брони, записанные в историю для пользователя, по времени.</summary>
    public static async Task<IReadOnlyList<HistoryEntry>> GetBookingRefusalsAsync(
        this CoordinationTestHost host,
        Guid userId)
    {
        var entries = await host.GetHistoryByInitiatorAsync(userId);
        return entries
            .Where(entry => entry is { ActionType: HistoryActionType.BookingCreated, Status: HistoryStatus.Rejected })
            .OrderBy(entry => entry.CreatedAt)
            .ToArray();
    }

    /// <summary>
    /// Кладёт бронь и ожидающее задание её срока на <paramref name="runAt"/> через публичные репозитории — например,
    /// устаревшее задание уже окончившейся брони. <paramref name="parkingId"/> — парковка брони, по умолчанию MVP.
    /// </summary>
    public static async Task<Guid> AddBookingWithDeadlineAsync(
        this CoordinationTestHost host,
        Guid userId,
        DateTimeOffset runAt,
        Action<Booking>? prepare = null,
        Guid? parkingId = null)
    {
        var booking = new Booking(userId, parkingId ?? host.ParkingId, host.Time.GetUtcNow());
        prepare?.Invoke(booking);
        await host.SeedAsync(async services =>
        {
            await services.GetRequiredService<IBookingRepository>().AddAsync(booking);
            await services.GetRequiredService<ISchedulerRepository>()
                .AddAsync(ScheduledTrigger.ForBookingDeadline(booking.Id, runAt));
        });
        return booking.Id;
    }
}
