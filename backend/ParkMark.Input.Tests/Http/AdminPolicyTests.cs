using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// Политика администратора на всех административных маршрутах: сотрудник получает <c>403 forbidden</c> в формате
/// ApiProblem раньше привязки и сценария, поэтому ни данных, ни ошибок ввода он не видит.
/// </summary>
public sealed partial class AdminPolicyTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    /// <summary>Каждая операция под <c>/api/v1/admin</c> отвечает сотруднику <c>403 forbidden</c>.</summary>
    [Fact]
    public async Task EmployeeIsForbiddenOnEveryAdministrativeOperation()
    {
        var operations = AdministrativeOperations();
        Assert.True(operations.Count >= 12, $"Найдено административных операций: {operations.Count}.");
        using var client = application.CreateAuthorizedClient(UserRole.Employee);

        foreach (var (method, path) in operations)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            if (method is "POST" or "PUT")
                request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);

            var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Forbidden, "forbidden");
            Assert.True(problem.Errors is null, $"{method} {path}: в ответе ошибки ввода.");
        }
    }

    /// <summary>Без access-токена административная операция — <c>401 unauthenticated</c>, а не <c>403</c>.</summary>
    [Fact]
    public async Task AnonymousIsUnauthenticatedOnAdministrativeOperation()
    {
        using var client = application.CreateClient();

        using var response = await client.GetAsync("/api/v1/admin/conflicts");

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    /// <summary>Методы и пути всех операций под <c>/api/v1/admin</c>; параметры маршрута заменены GUID.</summary>
    private IReadOnlyList<(string Method, string Path)> AdministrativeOperations() =>
        application.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("api/v1/admin/", StringComparison.Ordinal) == true)
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
                .Select(method => (method, "/" + RouteParameter().Replace(endpoint.RoutePattern.RawText!, Guid.NewGuid().ToString()))))
            .ToArray();

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();
}
