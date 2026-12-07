using Microsoft.Extensions.DependencyInjection;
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
}
