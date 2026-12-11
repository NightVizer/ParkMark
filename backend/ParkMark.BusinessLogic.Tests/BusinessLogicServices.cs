using Microsoft.Extensions.DependencyInjection;

namespace ParkMark.BusinessLogic.Tests;

/// <summary>Получает публичные контракты бизнес-логики только через точку регистрации слоя.</summary>
internal static class BusinessLogicServices
{
    /// <summary>Контейнер со слоем бизнес-логики; живёт всё время прогона, поэтому выданные правила не переживают его освобождения.</summary>
    private static readonly ServiceProvider Provider = new ServiceCollection().AddBusinessLogic().BuildServiceProvider();

    /// <summary>Возвращает реализацию указанного контракта из контейнера слоя.</summary>
    public static TContract Get<TContract>()
        where TContract : notnull
    {
        return Provider.GetRequiredService<TContract>();
    }
}
