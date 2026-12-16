using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace ParkMark.Input.Tests.Infrastructure;

/// <summary>
/// Подделка интерфейса координации: каждый вызов записывается и отвечает тем, что вернул <see cref="Respond"/>.
/// Нужна там, где настоящий сценарий не может дать нужный исход: сбой, неизвестный код отказа.
/// </summary>
public class FakeCoordinator<T> : DispatchProxy
    where T : class
{
    private readonly ConcurrentQueue<string> _calls = new();
    private Func<MethodInfo, object?[]?, object?> _respond = (method, _) =>
        throw new InvalidOperationException($"Вызов {method.Name} в тесте не ожидался.");

    /// <summary>Имена вызванных методов в порядке вызова.</summary>
    public IReadOnlyList<string> Calls => _calls.ToArray();

    /// <summary>Создаёт подделку, которая на любой вызов отвечает <paramref name="respond"/>.</summary>
    public static (T Coordinator, FakeCoordinator<T> Fake) Create(Func<MethodInfo, object?[]?, object?> respond)
    {
        var coordinator = Create<T, FakeCoordinator<T>>();
        var fake = (FakeCoordinator<T>)(object)coordinator;
        fake._respond = respond;
        return (coordinator, fake);
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        _calls.Enqueue(targetMethod.Name);
        return _respond(targetMethod, args);
    }
}

/// <summary>Приложение без базы данных с подменённым координатором.</summary>
public static class FakeCoordinatorApplication
{
    /// <summary>
    /// Возвращает приложение без базы данных, в котором <typeparamref name="T"/> заменён подделкой, отвечающей
    /// <paramref name="respond"/>.
    /// </summary>
    public static (WebApplicationFactory<Program> Application, FakeCoordinator<T> Fake) WithFake<T>(
        this ContractApplication application,
        Func<MethodInfo, object?[]?, object?> respond,
        RecordingLoggerProvider? log = null)
        where T : class
    {
        var (coordinator, fake) = FakeCoordinator<T>.Create(respond);
        var configured = application.WithWebHostBuilder(builder =>
        {
            if (log is not null)
                builder.ConfigureLogging(logging => logging.AddProvider(log));
            builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Scoped(_ => coordinator)));
        });
        return (configured, fake);
    }
}
