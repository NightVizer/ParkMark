using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// Ошибки выбора маршрута — неизвестный путь и неподдерживаемый метод — приходят в том же формате ApiProblem, что и
/// любая другая ошибка.
/// </summary>
public sealed class RoutingErrorTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    /// <summary>Неизвестный путь — <c>404 route_not_found</c>.</summary>
    [Theory]
    [InlineData("GET", "/api/v1/no-such-route")]
    [InlineData("POST", "/api/v1/auth/no-such-action")]
    [InlineData("GET", "/")]
    public async Task UnknownRouteIsRouteNotFoundProblem(string method, string path)
    {
        using var client = application.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        using var response = await client.SendAsync(request);

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.NotFound, "route_not_found");
        Assert.Null(problem.Errors);
    }

    /// <summary>Известный путь с неподдерживаемым методом — <c>405 method_not_allowed</c> и заголовок <c>Allow</c>.</summary>
    [Fact]
    public async Task UnsupportedMethodIsMethodNotAllowedProblem()
    {
        using var client = application.CreateClient();

        using var response = await client.GetAsync("/api/v1/auth/identify");

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.MethodNotAllowed, "method_not_allowed");
        Assert.Contains("POST", response.Content.Headers.Allow);
    }

    /// <summary>
    /// Отказ операции с её собственным <c>404</c> — объекта из пути нет — не подменяется ошибкой маршрута.
    /// </summary>
    [Fact]
    public async Task OperationNotFoundKeepsItsOwnCode()
    {
        var (app, _) = application.WithFake<ParkMark.Coordination.Notifications.INotificationCoordinator>(
            (_, _) => Task.FromResult(ParkMark.Coordination.ScenarioResult.Fail("notification_not_found")));
        await using (app)
        {
            using var client = app.CreateAuthorizedClient();

            using var response = await client.PostAsync($"/api/v1/notifications/{Guid.NewGuid()}/read", content: null);

            await ApiProblemAssert.ReadAsync(response, HttpStatusCode.NotFound, "notification_not_found");
        }
    }

    /// <summary>Коды ошибок маршрута описаны в описании документа OpenAPI: у них нет своей операции.</summary>
    [Fact]
    public async Task RoutingErrorCodesAreDocumented()
    {
        using var client = application.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));

        var description = document.RootElement.GetProperty("info").GetProperty("description").GetString();

        Assert.Contains("`404 route_not_found`", description);
        Assert.Contains("`405 method_not_allowed`", description);
    }
}
