using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Notifications;

/// <summary>
/// Проверяет ключ дедупликации уведомлений. Через координаторы повтор того же события до уведомления не доходит — брони
/// и задания отсекаются по статусу раньше, — поэтому ключ в доступе к БД проверяется через публичные репозитории
/// (решение пользователя 14.12.2026), а повтор внутри одного сценария — через координатор с правилами уведомлений,
/// передающими каждое событие дважды (Р4).
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class NotificationDeduplicationTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string DedupKey = "booking:event:BookingEnded:user";

    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>Проверяет, что ключ сохранённого уведомления виден до вставки, а у другого получателя — нет.</summary>
    [Fact]
    public async Task SavedDedupKeyIsSeenOnlyForItsRecipient()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await _host.SeedAsync(services =>
            services.GetRequiredService<INotificationRepository>().AddAsync(NotificationFor(user.Id)));

        await using var scope = _host.CreateScope();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationRepository>();

        Assert.True(await notifications.ExistsByDedupKeyAsync(user.Id, DedupKey));
        Assert.False(await notifications.ExistsByDedupKeyAsync(other.Id, DedupKey));
        Assert.False(await notifications.ExistsByDedupKeyAsync(user.Id, DedupKey + ":other"));
    }

    /// <summary>
    /// Проверяет страховку: второе уведомление тому же получателю с тем же ключом отклоняется при фиксации
    /// (<see cref="CommitResult.Failed"/>), и уведомление остаётся одно.
    /// </summary>
    [Fact]
    public async Task SecondNotificationWithSameDedupKeyIsRejectedOnCommit()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.SeedAsync(services =>
            services.GetRequiredService<INotificationRepository>().AddAsync(NotificationFor(user.Id)));

        await using var scope = _host.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.BeginAsync();
        await scope.ServiceProvider.GetRequiredService<INotificationRepository>().AddAsync(NotificationFor(user.Id));
        var commit = await unitOfWork.CommitAsync();

        Assert.Equal(CommitResult.Failed, commit);
        await using var check = _host.CreateScope();
        var page = await check.ServiceProvider.GetRequiredService<INotificationRepository>()
            .GetByUserIdAsync(user.Id, cursor: null, limit: 10);
        Assert.Single(page.Items);
    }

    /// <summary>
    /// Проверяет (Р4), что сценарий, дважды передавший в очередь одно и то же событие, завершается успешно: повтор
    /// с тем же ключом дедупликации пропускается, уведомление и push — по одному.
    /// </summary>
    [Fact]
    public async Task ScenarioPassingSameEventTwiceSucceedsWithOneNotification()
    {
        await using var host = await CoordinationTestHost.StartAsync(database, RepeatingNotificationRules.Install);
        var user = await host.RegisterAsync("EMP001");
        await host.AddPushSubscriptionAsync(user.Id);
        await host.AddSpotAsync();
        await host.CreateAcceptedBookingAsync(user.Id);
        host.SetTime(host.Time.GetUtcNow().AddHours(1));

        var report = await host.ProcessDueDeadlinesAsync();

        Assert.Equal(new DueRunReport(1, 0, 0), report);
        Assert.True((await host.GetCurrentBookingAsync(user.Id))!.ExtensionOffered);
        await host.ProcessDueRetriesAsync();
        var notification = await host.SingleNotificationOfAsync(user.Id);
        Assert.Equal(NotificationType.BookingExtensionOffered, notification.Type);
        Assert.Equal(NotificationStatus.Sent, notification.Status);
        Assert.Single(host.Pushes.Pushes);
    }

    /// <summary>
    /// Проверяет, что напоминание о брони, переданное в очередь дважды, даёт одно уведомление и один push.
    /// </summary>
    [Fact]
    public async Task ReminderPassedTwiceGivesOneNotification()
    {
        await using var host = await CoordinationTestHost.StartAsync(database, RepeatingNotificationRules.Install);
        var user = await host.RegisterAsync("EMP001");
        await host.AddPushSubscriptionAsync(user.Id);
        await host.AddSpotAsync();
        await host.CreateAcceptedBookingAsync(user.Id);
        host.SetTime(host.Time.GetUtcNow().AddMinutes(45));

        await host.ProcessDueDeadlinesAsync();
        await host.ProcessDueRetriesAsync();

        Assert.Equal(NotificationType.BookingReminder, (await host.SingleNotificationOfAsync(user.Id)).Type);
        Assert.Single(host.Pushes.Pushes);
    }

    /// <summary>
    /// Проверяет, что ответ владельца администратору, переданный в очередь дважды, даёт администратору одно
    /// уведомление.
    /// </summary>
    [Fact]
    public async Task OwnerAnswerPassedTwiceGivesAdminOneNotification()
    {
        await using var host = await CoordinationTestHost.StartAsync(database, RepeatingNotificationRules.Install);
        var admin = await host.RegisterAsync("ADM001");
        var occupant = await host.RegisterAsync("EMP001");
        var spotId = await host.AddSpotAsync();
        await host.OccupyAsync(occupant.Id, spotId);
        await host.AdminReleaseSpotAsync(admin.Id, spotId);

        await host.AnswerMoveRequestAsync(occupant.Id, spotId, willMove: false);

        Assert.Equal(NotificationType.MoveAnswered, (await host.SingleNotificationOfAsync(admin.Id)).Type);
    }

    private static Notification NotificationFor(Guid userId) =>
        new(userId, NotificationType.BookingEnded, "Бронь истекла", "Срок брони истёк.", DedupKey,
            CoordinationTestHost.StartTime);
}
