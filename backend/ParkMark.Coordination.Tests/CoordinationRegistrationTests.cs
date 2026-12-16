using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ParkMark.Coordination.Tests;

/// <summary>Проверяет единственную точку регистрации слоя координации.</summary>
public sealed class CoordinationRegistrationTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder().Build();

    /// <summary>Проверяет, что регистрация возвращает ту же коллекцию сервисов для цепочки вызовов.</summary>
    [Fact]
    public void AddCoordinationReturnsSameCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddCoordination(Configuration);

        Assert.Same(services, result);
    }

    /// <summary>Проверяет, что повторный вызов регистрации не дублирует зависимости.</summary>
    [Fact]
    public void RepeatedAddCoordinationDoesNotDuplicateRegistrations()
    {
        var services = new ServiceCollection();
        services.AddCoordination(Configuration);
        var countAfterFirstCall = services.Count;

        services.AddCoordination(Configuration);

        Assert.Equal(countAfterFirstCall, services.Count);
    }
}
