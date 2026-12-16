using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using ParkMark.Coordination;
using ParkMark.Coordination.Bookings;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Utility.Logging;

namespace ParkMark.Input.Tests.Hosting;

/// <summary>
/// «Запуск по времени» на приложении без БД: координаторы сроков подменены подделками, часы управляемые. Цикл вызывает
/// сроки броней, полночь парковки и повторы push по очереди, каждое задание — в своей области DI и области журнала.
/// </summary>
public sealed class TimeTriggerTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// После каждого интервала каждое задание вызвано по одному разу, по очереди. Каждый вызов получает свою область
    /// DI и область журнала <c>time-trigger.&lt;имя&gt;</c>; итог задания попадает в журнал.
    /// </summary>
    [Fact]
    public async Task EachIntervalRunsEveryJobOnceInItsOwnScope()
    {
        await using var loop = TriggerLoop.Start(application, enabled: true);
        loop.Time.Advance(Interval);
        await loop.WaitForCallsAsync(3);
        loop.Time.Advance(Interval);
        await loop.WaitForCallsAsync(6);

        Assert.Equal(
            [
                "ProcessDueDeadlinesAsync", "ProcessDueMidnightsAsync", "ProcessDueRetriesAsync",
                "ProcessDueDeadlinesAsync", "ProcessDueMidnightsAsync", "ProcessDueRetriesAsync"
            ],
            loop.Calls.Select(call => call.Method));
        Assert.Equal(
            [
                "time-trigger.booking-deadlines", "time-trigger.parking-midnights", "time-trigger.push-retries",
                "time-trigger.booking-deadlines", "time-trigger.parking-midnights", "time-trigger.push-retries"
            ],
            loop.Calls.Select(call => call.Operation));
        Assert.Equal(6, loop.Calls.Select(call => call.Scope).Distinct().Count());

        var completed = await loop.Log.WaitForAsync(entry =>
            entry.Property("EventCode") == "time-trigger.completed" && entry.Property("Job") == "booking-deadlines");
        Assert.Equal("time-trigger.booking-deadlines", completed.Property("Operation"));
        Assert.Equal("1", completed.Property("Handled"));
        Assert.Equal("2", completed.Property("Skipped"));
        Assert.Equal("3", completed.Property("Failed"));
    }

    /// <summary>
    /// Сбой одного задания журналируется с типом исключения и без его текста, остальные задания того же прохода
    /// выполняются, а цикл продолжается: на следующем интервале упавшее задание вызывается снова.
    /// </summary>
    [Fact]
    public async Task FailingJobIsLoggedAndDoesNotStopOthers()
    {
        await using var loop = TriggerLoop.Start(application, enabled: true, failBookingDeadlines: true);
        loop.Time.Advance(Interval);
        await loop.WaitForCallsAsync(3);
        loop.Time.Advance(Interval);
        await loop.WaitForCallsAsync(6);

        Assert.Equal(2, loop.Calls.Count(call => call.Method == "ProcessDueMidnightsAsync"));
        Assert.Equal(2, loop.Calls.Count(call => call.Method == "ProcessDueRetriesAsync"));
        Assert.Equal(2, loop.Calls.Count(call => call.Method == "ProcessDueDeadlinesAsync"));
        var failed = await loop.Log.WaitForAsync(entry => entry.Property("EventCode") == "time-trigger.failed");
        Assert.Equal(LogLevel.Error, failed.Level);
        Assert.Equal("booking-deadlines", failed.Property("Job"));
        Assert.Equal("time-trigger.booking-deadlines", failed.Property("Operation"));
        Assert.Equal(typeof(InvalidOperationException).FullName, failed.Property("ExceptionType"));
        Assert.DoesNotContain(TriggerLoop.SecretDetail, failed.Everything);
        await loop.Log.WaitForAsync(entry =>
            entry.Property("EventCode") == "time-trigger.completed" && entry.Property("Job") == "push-retries");
    }

    /// <summary>Выключенный цикл не вызывает ни одного задания, сколько бы ни прошло времени.</summary>
    [Fact]
    public async Task DisabledLoopRunsNoJobs()
    {
        await using var loop = TriggerLoop.Start(application, enabled: false);
        await loop.Log.WaitForAsync(entry => entry.Property("EventCode") == "time-trigger.disabled");

        loop.Time.Advance(TimeSpan.FromHours(2));

        await Assert.ThrowsAsync<TimeoutException>(() => loop.WaitForCallsAsync(1, TimeSpan.FromMilliseconds(500)));
        Assert.Empty(loop.Calls);
    }

    /// <summary>
    /// Интервал не больше нуля, меньше миллисекунды или длиннее, чем допускает таймер (около 49 суток), не даёт
    /// приложению стартовать; ошибка называет ключ настройки.
    /// </summary>
    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:05")]
    [InlineData("00:00:00.0001")]
    [InlineData("50.00:00:00")]
    public async Task ApplicationDoesNotStartWithoutValidInterval(string interval)
    {
        await using var app = application.WithWebHostBuilder(builder =>
            builder.UseSetting("TimeTriggers:Interval", interval));

        var error = Record.Exception(() => app.CreateClient());

        Assert.NotNull(error);
        Assert.Contains("TimeTriggers:Interval", Flatten(error));
    }

    private static string Flatten(Exception error) =>
        error is AggregateException aggregate
            ? string.Join(" | ", aggregate.Flatten().InnerExceptions.Select(Flatten))
            : error.Message + (error.InnerException is { } inner ? " | " + Flatten(inner) : "");

    /// <summary>
    /// Приложение без БД с управляемыми часами и подделками трёх координаторов сроков. Каждое разрешение координатора
    /// запоминает метод вызова, область DI и операцию журнала в момент разрешения.
    /// </summary>
    private sealed class TriggerLoop : IAsyncDisposable
    {
        /// <summary>Текст исключения упавшего задания: в журнал он попадать не должен.</summary>
        public const string SecretDetail = "строка подключения Host=db;Password=hunter2";

        private readonly ConcurrentQueue<(IServiceProvider Scope, string? Operation)> _resolutions = new();
        private readonly ConcurrentQueue<string> _methods = new();
        private WebApplicationFactory<Program> _app = null!;
        private HttpClient _client = null!;

        /// <summary>Управляемые часы приложения: сдвиг на интервал запускает проход цикла.</summary>
        public FakeTimeProvider Time { get; } = new(InputTestApplication.StartTime);

        /// <summary>Всё, что приложение записало в журнал.</summary>
        public RecordingLoggerProvider Log { get; } = new();

        /// <summary>Вызовы координаторов: метод, область DI и операция журнала.</summary>
        public IReadOnlyList<(string Method, IServiceProvider Scope, string? Operation)> Calls =>
            _methods.Zip(_resolutions, (method, resolution) => (method, resolution.Scope, resolution.Operation)).ToArray();

        /// <summary>
        /// Запускает приложение с циклом, включённым или выключенным, и интервалом 5 секунд. Подделка сроков броней
        /// отвечает итогом (1, 2, 3) или, при <paramref name="failBookingDeadlines"/>, бросает исключение.
        /// </summary>
        public static TriggerLoop Start(ContractApplication application, bool enabled, bool failBookingDeadlines = false)
        {
            var loop = new TriggerLoop();
            loop._app = application.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("TimeTriggers:Enabled", enabled ? "true" : "false");
                builder.UseSetting("TimeTriggers:Interval", Interval.ToString());
                builder.ConfigureLogging(logging => logging.AddProvider(loop.Log).SetMinimumLevel(LogLevel.Trace));
                builder.ConfigureTestServices(services =>
                {
                    services.Replace(ServiceDescriptor.Singleton<TimeProvider>(loop.Time));
                    loop.Replace<IBookingCoordinator>(services, () => failBookingDeadlines
                        ? throw new InvalidOperationException(SecretDetail)
                        : Task.FromResult(new DueRunReport(1, 2, 3)));
                    loop.Replace<IParkingDayCoordinator>(services, () => Task.FromResult(new DueRunReport(0, 0, 0)));
                    loop.Replace<INotificationCoordinator>(services, () => Task.FromResult(new DueRunReport(0, 0, 0)));
                });
            });
            try
            {
                loop._client = loop._app.CreateClient();
            }
            catch
            {
                loop._app.Dispose();
                throw;
            }

            return loop;
        }

        /// <summary>Ждёт, пока координаторы будут вызваны <paramref name="count"/> раз (по умолчанию не дольше 5 секунд).</summary>
        public async Task WaitForCallsAsync(int count, TimeSpan? limit = null)
        {
            using var timeout = new CancellationTokenSource(limit ?? TimeSpan.FromSeconds(5));
            while (_methods.Count < count)
            {
                if (timeout.IsCancellationRequested)
                    throw new TimeoutException($"Ожидалось {count} вызовов заданий, было {_methods.Count}.");
                await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);
            }
        }

        /// <summary>Останавливает приложение.</summary>
        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await _app.DisposeAsync();
        }

        private void Replace<T>(IServiceCollection services, Func<Task<DueRunReport>> respond)
            where T : class
        {
            var (coordinator, _) = FakeCoordinator<T>.Create((method, _) =>
            {
                _methods.Enqueue(method.Name);
                return respond();
            });
            services.Replace(ServiceDescriptor.Scoped(provider =>
            {
                _resolutions.Enqueue((provider, provider.GetRequiredService<ILogContextAccessor>().Current.Operation));
                return coordinator;
            }));
        }
    }
}
