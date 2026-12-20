using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Transactions;
using ParkMark.ExternalChannels.Map;
using ParkMark.ExternalChannels.Push;
using ParkMark.Input.Hosting;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Infrastructure;

/// <summary>
/// Настоящее приложение для одного теста: своя чистая база из шаблона, настоящие координация, бизнес-логика и доступ к
/// БД. Подменена только граница: управляемое время, запоминающий журнал, записывающие каналы push и карты.
/// «Запуск по времени» выключен, если тест не включил его настройками.
/// </summary>
public sealed class InputTestApplication : WebApplicationFactory<Program>
{
    /// <summary>Начальное время теста: понедельник, 09:00 по Москве.</summary>
    public static readonly DateTimeOffset StartTime = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    /// <summary>Запасная парковка MVP в тестах: её адрес получает отказ «Мест нет».</summary>
    public const string AlternativeAddress = "Запасная парковка, ул. Тестовая, 1";

    private readonly string _connectionString;
    private readonly Action<IServiceCollection>? _configure;
    private readonly IReadOnlyDictionary<string, string> _settings;

    private InputTestApplication(
        string connectionString,
        Action<IServiceCollection>? configure,
        IReadOnlyDictionary<string, string>? settings)
    {
        _connectionString = connectionString;
        _configure = configure;
        _settings = settings ?? new Dictionary<string, string>();
    }

    /// <summary>Парковка MVP, заданная в настройках координации.</summary>
    public Guid ParkingId { get; } = Guid.NewGuid();

    /// <summary>Управляемое время приложения.</summary>
    public FakeTimeProvider Time { get; } = new(StartTime);

    /// <summary>Всё, что приложение записало в журнал.</summary>
    public RecordingLoggerProvider Log { get; } = new();

    /// <summary>Все сигналы «карта изменилась».</summary>
    public RecordingMapUpdatePublisher MapUpdates { get; } = new();

    /// <summary>Все отправленные push.</summary>
    public RecordingWebPushSender Pushes { get; } = new();

    /// <summary>
    /// Поднимает приложение на новой чистой базе с парковкой MVP. <paramref name="configure"/> подменяет службы
    /// приложения после его собственных регистраций. <paramref name="floors"/> — этажи парковки с местами, которые
    /// сохраняются вместе с ней.
    /// <paramref name="settings"/> — настройки приложения поверх общих тестовых, например включённый «Запуск по времени».
    /// </summary>
    public static async Task<InputTestApplication> StartAsync(
        PostgresDatabase database,
        Action<IServiceCollection>? configure = null,
        IEnumerable<(string Number, ParkingSpot[] Spots)>? floors = null,
        IReadOnlyDictionary<string, string>? settings = null)
    {
        var application = new InputTestApplication(await database.CreateDatabaseAsync(), configure, settings);
        try
        {
            var initialFloors = (floors ?? [])
                .Select(floor => new Floor(application.ParkingId, floor.Number, floor.Spots))
                .ToArray();
            await application.SeedAsync(services =>
                services.GetRequiredService<IParkingRepository>().AddAsync(new Parking(
                    "Тестовая парковка", "Europe/Moscow", AlternativeAddress, initialFloors, id: application.ParkingId)));
            return application;
        }
        catch
        {
            await application.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Поднимает приложение на новой чистой базе без парковки: только миграции. Парковку MVP с ID
    /// <see cref="ParkingId"/> тест создаёт сам, например подготовкой базы с демо-парковкой.
    /// </summary>
    public static async Task<InputTestApplication> StartWithoutParkingAsync(PostgresDatabase database) =>
        new(await database.CreateDatabaseAsync(), configure: null, settings: null);

    /// <summary>Выполняет подготовку базы, как <c>--prepare-database</c>, с настройками этого приложения.</summary>
    public Task PrepareDatabaseAsync(bool seedDemoParking) =>
        DatabasePreparation.RunAsync(Services, Services.GetRequiredService<IConfiguration>(), seedDemoParking);

    /// <summary>Вызывает службу приложения в отдельной области DI, например чтобы подготовить данные сценарием.</summary>
    public async Task<TResult> CallAsync<TService, TResult>(Func<TService, Task<TResult>> call)
        where TService : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>Готовит данные теста через публичные репозитории в одной транзакции.</summary>
    public async Task SeedAsync(Func<IServiceProvider, Task> seed)
    {
        await using var scope = Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.BeginAsync();
        await seed(scope.ServiceProvider);
        if (await unitOfWork.CommitAsync() != CommitResult.Succeeded)
            throw new InvalidOperationException("Не удалось сохранить данные теста.");
    }

    /// <summary>Добавляет на уже сохранённую парковку MVP этаж с местами и их метками и возвращает ID этажа.</summary>
    public async Task<Guid> AddFloorAsync(string number, params ParkingSpot[] spots)
    {
        var floor = new Floor(ParkingId, number, spots);
        await SeedAsync(async services =>
        {
            var parking = await services.GetRequiredService<IParkingRepository>().GetByIdAsync(ParkingId)
                ?? throw new InvalidOperationException("Парковки MVP нет в базе.");
            parking.AddFloor(floor);
        });
        return floor.Id;
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        foreach (var (key, value) in TestSettings.Defaults)
            builder.UseSetting(key, value);
        builder.UseSetting("ConnectionStrings:ParkMark", _connectionString);
        builder.UseSetting("Coordination:ParkingId", ParkingId.ToString());
        foreach (var (key, value) in _settings)
            builder.UseSetting(key, value);

        builder.ConfigureLogging(logging => logging.AddProvider(Log).SetMinimumLevel(LogLevel.Trace));
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Time));
            services.Replace(ServiceDescriptor.Singleton<IMapUpdatePublisher>(MapUpdates));
            services.Replace(ServiceDescriptor.Singleton<IWebPushSender>(Pushes));
            _configure?.Invoke(services);
        });
    }

    /// <summary>Останавливает приложение и закрывает соединения своей базы.</summary>
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await using var connection = new NpgsqlConnection(_connectionString);
        NpgsqlConnection.ClearPool(connection);
    }
}
