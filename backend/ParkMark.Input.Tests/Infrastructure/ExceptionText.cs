namespace ParkMark.Input.Tests.Infrastructure;

/// <summary>Текст исключения вместе с вложенными, например чтобы найти ключ настройки в ошибке старта.</summary>
public static class ExceptionText
{
    /// <summary>Сообщения исключения и всех вложенных (в том числе в <see cref="AggregateException"/>) одной строкой.</summary>
    public static string Flatten(Exception error) =>
        error is AggregateException aggregate
            ? string.Join(" | ", aggregate.Flatten().InnerExceptions.Select(Flatten))
            : error.Message + (error.InnerException is { } inner ? " | " + Flatten(inner) : "");
}
