using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ParkMark.BusinessLogic.Access;

namespace ParkMark.BusinessLogic;

/// <summary>Регистрирует внешние контракты бизнес-логики на их внутренние реализации.</summary>
public static class BusinessLogicRegistration
{
    /// <summary>Добавляет правила бизнес-логики в контейнер; повторный вызов не дублирует регистрации.</summary>
    public static IServiceCollection AddBusinessLogic(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IUserAccessRules, UserAccessRules>();
        services.TryAddSingleton<IUserTagRules, UserTagRules>();

        return services;
    }
}
