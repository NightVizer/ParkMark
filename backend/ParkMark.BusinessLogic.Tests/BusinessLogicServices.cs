using Microsoft.Extensions.DependencyInjection;

namespace ParkMark.BusinessLogic.Tests;

/// <summary>Получает публичные контракты бизнес-логики только через точку регистрации слоя.</summary>
internal static class BusinessLogicServices
{
    /// <summary>Регистрирует слой в новом контейнере и возвращает реализацию указанного контракта.</summary>
    public static TContract Get<TContract>()
        where TContract : notnull
    {
        var services = new ServiceCollection();
        services.AddBusinessLogic();
        using var provider = services.BuildServiceProvider();

        return provider.GetRequiredService<TContract>();
    }
}
