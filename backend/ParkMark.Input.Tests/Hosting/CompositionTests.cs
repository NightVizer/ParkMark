using Microsoft.Extensions.DependencyInjection;
using ParkMark.BusinessLogic.Access;
using ParkMark.Coordination.Accounts;
using ParkMark.DataAccess.Interfaces;
using ParkMark.ExternalChannels.Map;
using ParkMark.ExternalChannels.Notifications;
using ParkMark.ExternalChannels.Push;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Tests.Hosting;

/// <summary>
/// Сборка приложения: слои, включая внешние каналы, зарегистрированы.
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
        services.GetRequiredService<INotificationUpdatePublisher>();
    }
}
