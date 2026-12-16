using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Repositories;
using ParkMark.DataAccess.Transactions;

namespace ParkMark.DataAccess;

/// <summary>Единая точка регистрации слоя доступа к БД.</summary>
public static class DataAccessRegistration
{
    /// <summary>
    /// Регистрирует контекст БД, единицу работы и репозитории в области запроса. Настройка подключения вызывается
    /// при первом создании контекста.
    /// </summary>
    public static IServiceCollection AddDataAccess(
        this IServiceCollection services,
        Action<IServiceProvider, DbContextOptionsBuilder> configureDatabase)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureDatabase);

        services.AddDbContext<ParkMarkDbContext>(configureDatabase);
        services.TryAddScoped<IUnitOfWork, UnitOfWork>();
        services.TryAddScoped<IUserRepository, UserRepository>();
        services.TryAddScoped<IParkingRepository, ParkingRepository>();
        services.TryAddScoped<IBookingRepository, BookingRepository>();
        services.TryAddScoped<IOccupancyEventRepository, OccupancyEventRepository>();
        services.TryAddScoped<IHistoryRepository, HistoryRepository>();
        services.TryAddScoped<INotificationRepository, NotificationRepository>();
        services.TryAddScoped<IPushSubscriptionRepository, PushSubscriptionRepository>();
        services.TryAddScoped<ISchedulerRepository, ScheduledTriggerRepository>();
        services.TryAddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.TryAddScoped<IAdminQuestionRepository, AdminQuestionRepository>();
        return services;
    }
}
