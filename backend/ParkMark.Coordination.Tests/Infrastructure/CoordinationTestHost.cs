using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ParkMark.BusinessLogic;
using ParkMark.DataAccess;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;
using ParkMark.ExternalChannels.Map;
using ParkMark.ExternalChannels.Notifications;
using ParkMark.ExternalChannels.Push;
using ParkMark.Models.Entity;
using ParkMark.Utility.Logging;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>
/// Приложение для одного теста: своя чистая база, настоящие координация, бизнес-логика и доступ к БД; подменена
/// только граница — время, вывод журнала, сигнал карты и отправка push.
/// </summary>
public sealed class CoordinationTestHost : IAsyncDisposable
{
    /// <summary>Начальное время теста: понедельник, 09:00 по Москве.</summary>
    public static readonly DateTimeOffset StartTime = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    private readonly ServiceProvider _provider;
    private readonly string _connectionString;
    private int _floorCount;

    private CoordinationTestHost(
        string connectionString,
        Action<IServiceCollection>? configure,
        IReadOnlyDictionary<string, string?>? settings)
    {
        _connectionString = connectionString;
        ParkingId = Guid.NewGuid();
        Time = new FakeTimeProvider(StartTime);
        Log = new RecordingLoggerProvider();
        MapUpdates = new RecordingMapUpdatePublisher();
        Pushes = new RecordingWebPushSender();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Coordination:ParkingId"] = ParkingId.ToString()
            })
            .AddInMemoryCollection(settings ?? new Dictionary<string, string?>())
            .Build();

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.ClearProviders().AddProvider(Log).SetMinimumLevel(LogLevel.Trace));
        services.AddSingleton<TimeProvider>(Time);
        services.AddSingleton<IMapUpdatePublisher>(MapUpdates);
        services.AddSingleton<INotificationUpdatePublisher, NullNotificationUpdatePublisher>();
        services.AddSingleton<IWebPushSender>(Pushes);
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

    private sealed class NullNotificationUpdatePublisher : INotificationUpdatePublisher
    {
        public Task PublishAsync(Guid userId, Guid notificationId, CancellationToken ct) => Task.CompletedTask;
    }

    /// <summary>Парковка MVP, заданная в конфигурации координации.</summary>
    public Guid ParkingId { get; }

    /// <summary>Управляемое время сценариев.</summary>
    public FakeTimeProvider Time { get; }

    /// <summary>Всё, что сценарии записали в журнал.</summary>
    public RecordingLoggerProvider Log { get; }

    /// <summary>Все сигналы «карта изменилась», отправленные сценариями.</summary>
    public RecordingMapUpdatePublisher MapUpdates { get; }

    /// <summary>Все push, отправленные после фиксации сценариев.</summary>
    public RecordingWebPushSender Pushes { get; }

    /// <summary>Запасная парковка MVP в тестах: её адрес получает отказ «Мест нет».</summary>
    public const string AlternativeAddress = "Запасная парковка, ул. Тестовая, 1";

    /// <summary>Название парковки MVP в тестах.</summary>
    public const string ParkingName = "Тестовая парковка";

    /// <summary>
    /// Поднимает приложение на новой чистой базе и создаёт в ней парковку MVP. <paramref name="initialSpots"/> —
    /// места этажа «0», созданные вместе с парковкой. <paramref name="settings"/> —
    /// дополнительные настройки конфигурации, например «Coordination:DueBatchSize».
    /// </summary>
    public static async Task<CoordinationTestHost> StartAsync(
        PostgresDatabase database,
        Action<IServiceCollection>? configure = null,
        IReadOnlyList<ParkingSpot>? initialSpots = null,
        IReadOnlyDictionary<string, string?>? settings = null)
    {
        var host = new CoordinationTestHost(await database.CreateDatabaseAsync(), configure, settings);
        await host.SeedAsync(async services =>
        {
            var parking = new Parking(ParkingName, "Europe/Moscow", AlternativeAddress, id: host.ParkingId);
            if (initialSpots is { Count: > 0 })
                parking.AddFloor(new Floor(parking.Id, "0", initialSpots));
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
    /// состояние до сохранения, например занять его. <paramref name="createdAt"/> — время создания места; без него
    /// место ведёт себя как место старых данных.
    /// </summary>
    public async Task<Guid> AddSpotAsync(Action<ParkingSpot>? prepare = null, DateTimeOffset? createdAt = null)
    {
        var floorNumber = Interlocked.Increment(ref _floorCount).ToString(CultureInfo.InvariantCulture);
        var spot = new ParkingSpot($"{floorNumber}-1", createdAt: createdAt);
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
    /// Добавляет бронь пользователя на парковке MVP, созданную в текущее время теста, без задания срока.
    /// <paramref name="prepare"/> может перевести бронь в нужный статус до сохранения.
    /// </summary>
    public async Task<Guid> AddBookingAsync(Guid userId, Action<Booking>? prepare = null)
    {
        var booking = new Booking(userId, ParkingId, Time.GetUtcNow());
        prepare?.Invoke(booking);
        await SeedAsync(services => services.GetRequiredService<IBookingRepository>().AddAsync(booking));
        return booking.Id;
    }

    /// <summary>Открывает область DI, как один HTTP-запрос, для работы с репозиториями напрямую.</summary>
    public AsyncServiceScope CreateScope() => _provider.CreateAsyncScope();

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

    /// <summary>
    /// Выполняет SQL прямо в базе теста, мимо модели: так тест кладёт данные, которые модель не даёт создать, например
    /// испорченное место. Параметры — пары «имя — значение» для <c>@имя</c> в тексте.
    /// </summary>
    public async Task ExecuteSqlAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        if (await command.ExecuteNonQueryAsync() == 0)
            throw new InvalidOperationException("SQL теста не изменил ни одной строки.");
    }

    /// <summary>Возвращает службу приложения уровня корня, например фабрику контекста журнала.</summary>
    public T GetRequiredService<T>()
        where T : notnull => _provider.GetRequiredService<T>();

    /// <summary>
    /// Освобождает контейнер зависимостей и закрывает соединения своей базы: иначе простаивающие соединения пулов
    /// всех тестов упираются в предел подключений PostgreSQL.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        await using var connection = new NpgsqlConnection(_connectionString);
        NpgsqlConnection.ClearPool(connection);
    }
}
