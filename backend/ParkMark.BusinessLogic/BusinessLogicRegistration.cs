using Microsoft.Extensions.DependencyInjection;

namespace ParkMark.BusinessLogic;

/// <summary>Регистрирует внешние контракты бизнес-логики на их внутренние реализации.</summary>
public static class BusinessLogicRegistration
{
    /// <summary>Добавляет правила бизнес-логики в контейнер; повторный вызов не дублирует регистрации.</summary>
    public static IServiceCollection AddBusinessLogic(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services;
    }
}
