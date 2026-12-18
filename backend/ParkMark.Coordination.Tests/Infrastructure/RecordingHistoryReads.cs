using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.DataAccess.Interfaces;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>
/// Настоящий репозиторий истории, который запоминает имя каждого вызванного метода: так тест видит, читал ли сценарий
/// историю. Все вызовы идут в настоящий репозиторий.
/// </summary>
public class RecordingHistoryReads : DispatchProxy
{
    private IHistoryRepository _inner = null!;
    private ConcurrentQueue<string> _calls = null!;

    /// <summary>
    /// Заменяет зарегистрированный репозиторий истории обёрткой и возвращает очередь имён вызванных методов, одну на
    /// приложение теста.
    /// </summary>
    public static ConcurrentQueue<string> Install(IServiceCollection services)
    {
        var original = services.Single(descriptor => descriptor.ServiceType == typeof(IHistoryRepository));
        var implementation = original.ImplementationType
            ?? throw new InvalidOperationException("Репозиторий истории зарегистрирован не типом.");
        services.Remove(original);
        var calls = new ConcurrentQueue<string>();
        services.Add(new ServiceDescriptor(
            typeof(IHistoryRepository),
            provider =>
            {
                var proxy = Create<IHistoryRepository, RecordingHistoryReads>();
                var recording = (RecordingHistoryReads)(object)proxy;
                recording._inner = (IHistoryRepository)ActivatorUtilities.CreateInstance(provider, implementation);
                recording._calls = calls;
                return proxy;
            },
            original.Lifetime));
        return calls;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        _calls.Enqueue(targetMethod.Name);
        try
        {
            return targetMethod.Invoke(_inner, args);
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(e.InnerException);
            throw;
        }
    }
}
