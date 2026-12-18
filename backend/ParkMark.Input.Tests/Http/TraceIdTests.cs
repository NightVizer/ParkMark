using System.Net;
using System.Net.Http.Json;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Http;

/// <summary>Один trace ID на запрос: в заголовке ответа, в теле ошибки и в журнале запроса.</summary>
[Collection(PostgresCollection.Name)]
public sealed class TraceIdTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string IncomingTraceId = "4bf92f3577b34da6a3ce929d0e0e4736";
    private const string TraceParent = $"00-{IncomingTraceId}-00f067aa0ba902b7-01";

    private InputTestApplication? _app;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public async Task InitializeAsync() => _app = await InputTestApplication.StartAsync(database);

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>Заголовок <c>X-Trace-Id</c> есть у успеха, у отказа, у неизвестного маршрута и у документа OpenAPI.</summary>
    [Fact]
    public async Task EveryResponseCarriesTraceIdHeader()
    {
        using var client = App.CreateClient();

        using var success = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "EMP001" });
        using var denied = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "NOBODY" });
        using var unknownRoute = await client.GetAsync("/api/v1/no-such-route");
        using var document = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.NoContent, success.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownRoute.StatusCode);
        string[] ids =
        [
            ApiProblemAssert.TraceId(success),
            ApiProblemAssert.TraceId(denied),
            ApiProblemAssert.TraceId(unknownRoute),
            ApiProblemAssert.TraceId(document)
        ];
        Assert.All(ids, id => Assert.Matches("^[0-9a-f]{32}$", id));
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    /// <summary>Переданный <c>traceparent</c> задаёт trace ID: он же в заголовке ответа и в <c>traceId</c> ошибки.</summary>
    [Fact]
    public async Task TraceParentDefinesTheTraceId()
    {
        using var client = App.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/identify")
        {
            Content = JsonContent.Create(new { employeeId = "NOBODY" })
        };
        request.Headers.Add("traceparent", TraceParent);

        using var response = await client.SendAsync(request);

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "employee_not_found");
        Assert.Equal(IncomingTraceId, problem.TraceId);
    }

    /// <summary>Неверный <c>traceparent</c> не ломает запрос: trace ID создаётся заново.</summary>
    [Fact]
    public async Task MalformedTraceParentIsReplacedWithNewTraceId()
    {
        using var client = App.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/identify")
        {
            Content = JsonContent.Create(new { employeeId = "EMP001" })
        };
        request.Headers.TryAddWithoutValidation("traceparent", "not-a-trace-parent");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Matches("^[0-9a-f]{32}$", ApiProblemAssert.TraceId(response));
    }

    /// <summary>Событие журнала запроса несёт тот же trace ID и операцию «метод + шаблон маршрута».</summary>
    [Fact]
    public async Task RequestLogEventCarriesTraceIdAndOperation()
    {
        using var client = App.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/identify")
        {
            Content = JsonContent.Create(new { employeeId = "NOBODY" })
        };
        request.Headers.Add("traceparent", TraceParent);

        using var response = await client.SendAsync(request);

        var entry = await App.Log.WaitForAsync(e =>
            e.Property("EventCode") == "api.request" && e.Property("TraceId") == IncomingTraceId);
        Assert.Equal("POST /api/v1/auth/identify", entry.Property("Operation"));
        Assert.Equal("400", entry.Property("Status"));
    }
}
