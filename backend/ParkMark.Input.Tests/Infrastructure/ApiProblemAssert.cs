using System.Net;
using System.Text.Json;

namespace ParkMark.Input.Tests.Infrastructure;

/// <summary>Тело ответа об ошибке, как его видит клиент.</summary>
public sealed record ProblemBody(
    string Type,
    string Title,
    int Status,
    string Code,
    string TraceId,
    Dictionary<string, string[]>? Errors,
    string? AlternativeAddress);

/// <summary>Проверки единого формата ответа об ошибке.</summary>
public static class ApiProblemAssert
{
    /// <summary>Заголовок ответа с trace ID запроса.</summary>
    public const string TraceIdHeader = "X-Trace-Id";

    /// <summary>
    /// Проверяет, что ответ — ApiProblem с ожидаемым статусом и кодом: <c>type</c> из кода, заголовок на русском,
    /// <c>traceId</c> совпадает с заголовком <c>X-Trace-Id</c>. Возвращает тело.
    /// </summary>
    public static async Task<ProblemBody> ReadAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"Ожидался {(int)status}, получен {(int)response.StatusCode}: {text}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = JsonSerializer.Deserialize<ProblemBody>(text, JsonSerializerOptions.Web)!;
        Assert.Equal($"urn:parkmark:error:{code}", problem.Type);
        Assert.Equal(code, problem.Code);
        Assert.Equal((int)status, problem.Status);
        Assert.Matches("[А-Яа-яЁё]", problem.Title);
        Assert.False(string.IsNullOrWhiteSpace(problem.TraceId));
        Assert.Equal(problem.TraceId, TraceId(response));
        return problem;
    }

    /// <summary>Значение заголовка <c>X-Trace-Id</c>; падает, если заголовка нет или он не один.</summary>
    public static string TraceId(HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues(TraceIdHeader, out var values), "У ответа нет заголовка X-Trace-Id.");
        return Assert.Single(values);
    }
}
