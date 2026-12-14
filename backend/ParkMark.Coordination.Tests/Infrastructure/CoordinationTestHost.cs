using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using ParkMark.BusinessLogic;
using ParkMark.DataAccess;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>
/// Приложение для одного теста: своя чистая база, настоящие координация, бизнес-логика и доступ к БД; подменена
/// только граница — время и вывод журнала.
/// </summary>
public sealed class CoordinationTestHost : IAsyncDisposable
{
    /// <summary>Начальное время теста: понедельник, 09:00 по Москве.</summary>
    public static readonly DateTimeOffset StartTime = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    private readonly ServiceProvider _provider;
    private int _floorCount;

    private CoordinationTestHost(string connectionString, Action<IServiceCollection>? configure)
    {
        ParkingId = Guid.NewGuid();
        Time = new FakeTimeProvider(StartTime);
        Log = new RecordingLoggerProvider();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Coordination:ParkingId"] = ParkingId.ToString()
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.ClearProviders().AddProvider(Log).SetMinimumLevel(LogLevel.Trace));
        services.AddSingleton<TimeProvider>(Time);
        services.AddDataAccess((_, options) => options.UseNpgsql(connectionString));
        services.AddBusinessLogic();
        services.AddUtilityLogging();
        services.AddCoordination(configuration);
        configure?.Invoke(services);

        _provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });
    }

    /// <summary>Парковка MVP, заданная в конфигурации координации.</summary>
    public Guid ParkingId { get; }

    /// <summary>Управляемое время сценариев.</summary>
    public FakeTimeProvider Time { get; }

    /// <summary>Всё, что сценарии записали в журнал.</summary>
    public RecordingLoggerProvider Log { get; }

    /// <summary>Поднимает приложение на новой чистой базе и создаёт в ней парковку MVP.</summary>
    public static async Task<CoordinationTestHost> StartAsync(
        PostgresDatabase database,
        Action<IServiceCollection>? configure = null)
    {
        var host = new CoordinationTestHost(await database.CreateDatabaseAsync(), configure);
        await host.SeedAsync(async services =>
        {
            var parking = new Parking("Тестовая парковка", "Europe/Moscow", "Запасная парковка, ул. Тестовая, 1",
                id: host.ParkingId);
            await services.GetRequiredService<IParkingRepository>().AddAsync(parking);
        });
        return host;
    }

    /// <summary>Вызывает сервис в отдельной области DI, как один HTTP-запрос или один проход задания.</summary>
    public async Task<TResult> CallAsync<TService, TResult>(Func<TService, Task<TResult>> call)
        where TService : notnull
    {
        await using var scope = _provider.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>Вызывает сервис без результата в отдельной области DI.</summary>
    public async Task CallAsync<TService>(Func<TService, Task> call)
        where TService : notnull
    {
        await using var scope = _provider.CreateAsyncScope();
        await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>
    /// Добавляет на парковку MVP новый этаж с одним местом. <paramref name="prepare"/> может перевести место в нужное
    /// состояние до сохранения, например занять его.
    /// </summary>
    public async Task<Guid> AddSpotAsync(Action<ParkingSpot>? prepare = null)
    {
        var floorNumber = Interlocked.Increment(ref _floorCount).ToString(CultureInfo.InvariantCulture);
        var spot = new ParkingSpot($"{floorNumber}-1");
        prepare?.Invoke(spot);
        await SeedAsync(async services =>
        {
            var parking = await services.GetRequiredService<IParkingRepository>().GetByIdAsync(ParkingId)
                ?? throw new InvalidOperationException("Парковки MVP нет в базе.");
            parking.AddFloor(new Floor(parking.Id, floorNumber, [spot]));
        });
        return spot.Id;
    }

    /// <summary>
    /// Добавляет бронь пользователя на парковке MVP. <paramref name="prepare"/> может перевести бронь в нужный
    /// статус до сохранения.
    /// </summary>
    public async Task<Guid> AddBookingAsync(Guid userId, Action<Booking>? prepare = null)
    {
        var booking = new Booking(userId, ParkingId);
        prepare?.Invoke(booking);
        await SeedAsync(services => services.GetRequiredService<IBookingRepository>().AddAsync(booking));
        return booking.Id;
    }

    /// <summary>Готовит данные теста через публичные репозитории в одной транзакции.</summary>
    public async Task SeedAsync(Func<IServiceProvider, Task> seed)
    {
        await using var scope = _provider.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.BeginAsync();
        await seed(scope.ServiceProvider);
        if (await unitOfWork.CommitAsync() != CommitResult.Succeeded)
            throw new InvalidOperationException("Не удалось сохранить данные теста.");
    }

    /// <summary>Возвращает службу приложения уровня корня, например фабрику контекста журнала.</summary>
    public T GetRequiredService<T>()
        where T : notnull => _provider.GetRequiredService<T>();

    /// <summary>Освобождает контейнер зависимостей.</summary>
    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
