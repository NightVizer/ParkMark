using Microsoft.Extensions.DependencyInjection;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Notifications;

/// <summary>
/// Проверяет ключ дедупликации уведомлений в доступе к БД. Через координаторы повтор того же события до уведомления не
/// доходит — брони и задания отсекаются по статусу раньше, — поэтому тест работает через публичные репозитории
/// (решение пользователя 14.12.2026).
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

    private static Notification NotificationFor(Guid userId) =>
        new(userId, NotificationType.BookingEnded, "Бронь истекла", "Срок брони истёк.", DedupKey,
            CoordinationTestHost.StartTime);
}
