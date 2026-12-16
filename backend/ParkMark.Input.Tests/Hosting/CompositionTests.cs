using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ParkMark.BusinessLogic.Access;
using ParkMark.Coordination.Accounts;
using ParkMark.DataAccess.Interfaces;
using ParkMark.ExternalChannels.Map;
using ParkMark.ExternalChannels.Push;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Tests.Hosting;

/// <summary>
/// Сборка приложения: слои зарегистрированы, а временные каналы push и карты только пишут в журнал.
/// </summary>
public sealed class CompositionTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    /// <summary>Время, журнал Utility, бизнес-логика, доступ к БД и координация доступны из приложения.</summary>
    [Fact]
    public async Task LayersAreRegistered()
    {
        await using var scope = application.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;

        Assert.Same(TimeProvider.System, services.GetRequiredService<TimeProvider>());
        services.GetRequiredService<ILogContextScopeFactory>();
        services.GetRequiredService<IAppLogger<CompositionTests>>();
        services.GetRequiredService<IUserAccessRules>();
        services.GetRequiredService<IUserRepository>();
        services.GetRequiredService<IAccountCoordinator>();
        services.GetRequiredService<IWebPushSender>();
        services.GetRequiredService<IMapUpdatePublisher>();
    }

    /// <summary>
    /// Временная отправка push: событие журнала без адреса доставки и ключей, исход «не доставлено», без исключений.
    /// </summary>
    [Fact]
    public async Task TemporaryPushSenderOnlyLogsAndReportsFailure()
    {
        var log = new RecordingLoggerProvider();
        await using var app = application.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(log)));
        var sender = app.Services.GetRequiredService<IWebPushSender>();
        var subscription = new PushSubscription(
            Guid.NewGuid(), "https://push.example/secret-endpoint", "p256dh-secret-key", "auth-secret", DateTimeOffset.UtcNow);
        var message = new PushMessage(
            Guid.NewGuid(), NotificationType.BookingReminder, "Бронь истекла", "Текст", "/bookings/current");

        var result = await sender.SendAsync(subscription, message, CancellationToken.None);

        Assert.Equal(PushDeliveryResult.Failed, result);
        var entry = Assert.Single(log.WithCode("push.stub"));
        Assert.Equal(message.NotificationId.ToString(), entry.Property("NotificationId"));
        Assert.DoesNotContain("secret-endpoint", entry.Everything);
        Assert.DoesNotContain("p256dh-secret-key", entry.Everything);
        Assert.DoesNotContain("auth-secret", entry.Everything);
    }

    /// <summary>Временный сигнал карты пишет в журнал число изменённых мест и не бросает исключений.</summary>
    [Fact]
    public async Task TemporaryMapPublisherOnlyLogsSpotCount()
    {
        var log = new RecordingLoggerProvider();
        await using var app = application.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(log)));
        var publisher = app.Services.GetRequiredService<IMapUpdatePublisher>();

        await publisher.PublishAsync(Guid.NewGuid(), [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()], CancellationToken.None);

        var entry = Assert.Single(log.WithCode("map.stub"));
        Assert.Equal("3", entry.Property("SpotCount"));
    }
}
