using Microsoft.Extensions.DependencyInjection;
using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Analytics;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.History;
using ParkMark.BusinessLogic.Notifications;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;
using Xunit;

namespace ParkMark.BusinessLogic.Tests;

/// <summary>Проверяет единственную точку регистрации слоя бизнес-логики.</summary>
public sealed class BusinessLogicRegistrationTests
{
    /// <summary>Проверяет, что регистрация возвращает ту же коллекцию сервисов для цепочки вызовов.</summary>
    [Fact]
    public void AddBusinessLogicReturnsSameCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddBusinessLogic();

        Assert.Same(services, result);
    }

    /// <summary>Проверяет, что повторный вызов регистрации не дублирует зависимости.</summary>
    [Fact]
    public void RepeatedAddBusinessLogicDoesNotDuplicateRegistrations()
    {
        var services = new ServiceCollection();
        services.AddBusinessLogic();
        var countAfterFirstCall = services.Count;

        services.AddBusinessLogic();

        Assert.Equal(countAfterFirstCall, services.Count);
    }

    /// <summary>Проверяет, что каждый внешний контракт зарегистрирован ровно один раз как Singleton даже после повторной регистрации.</summary>
    [Theory]
    [InlineData(typeof(IUserAccessRules))]
    [InlineData(typeof(IUserTagRules))]
    [InlineData(typeof(ICapacityRules))]
    [InlineData(typeof(ISpotSelectionRules))]
    [InlineData(typeof(IManualSpotRules))]
    [InlineData(typeof(IAdminSpotRules))]
    [InlineData(typeof(INightCheckRules))]
    [InlineData(typeof(IOccupancyReplyRules))]
    [InlineData(typeof(IBookingRules))]
    [InlineData(typeof(IBookingSpotChangeRules))]
    [InlineData(typeof(IOfflineActionRules))]
    [InlineData(typeof(INotificationRules))]
    [InlineData(typeof(IDeliveryRetryRules))]
    [InlineData(typeof(IHistoryRecordRules))]
    [InlineData(typeof(IHistoryRetentionRules))]
    [InlineData(typeof(IAnalyticsRules))]
    public void ContractIsRegisteredOnceAsSingleton(Type contract)
    {
        var services = new ServiceCollection();
        services.AddBusinessLogic();
        services.AddBusinessLogic();

        var descriptor = Assert.Single(services, service => service.ServiceType == contract);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }
}
