using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Security;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Contract;

/// <summary>
/// Статическая проверка: уровень доступа, который видит Swagger (<see cref="ApiAccessAttribute"/>), совпадает с
/// авторизацией, которую применяет приложение, у каждой операции. Открытая операция — <c>[AllowAnonymous]</c>,
/// административная — политика <c>Admin</c>, остальные — только вошедший пользователь.
/// </summary>
public sealed class AccessMetadataTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    /// <summary>У всех операций метаданные Swagger и авторизация совпадают.</summary>
    [Fact]
    public void SwaggerAccessMatchesAuthorizationOfEveryOperation()
    {
        var operations = application.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => (Endpoint: endpoint, Action: endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()))
            .Where(operation => operation.Action is not null)
            .ToArray();
        Assert.Equal(40, operations.Length);

        var mismatches = operations
            .Select(operation =>
            {
                var documented = DocumentedAccess(operation.Action!);
                var applied = AppliedAccess(operation.Endpoint);
                return documented == applied
                    ? null
                    : $"{operation.Endpoint.RoutePattern.RawText} ({operation.Action!.ActionName}): Swagger — {Name(documented)}, авторизация — {Name(applied)}";
            })
            .OfType<string>()
            .ToArray();

        Assert.True(mismatches.Length == 0, string.Join(Environment.NewLine, mismatches));
    }

    /// <summary>Все операции под <c>/api/v1/admin</c> административные.</summary>
    [Fact]
    public void EveryAdminRouteRequiresAdministrator()
    {
        var notAdministrative = application.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("api/v1/admin/", StringComparison.Ordinal) == true)
            .Where(endpoint => AppliedAccess(endpoint) != ApiAccessLevel.Administrator)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ToArray();

        Assert.Empty(notAdministrative);
    }

    /// <summary>Уровень доступа для Swagger: атрибут метода важнее атрибута контроллера; без атрибута — вошедший пользователь.</summary>
    private static ApiAccessLevel? DocumentedAccess(ControllerActionDescriptor action) =>
        (action.MethodInfo.GetCustomAttributes(typeof(ApiAccessAttribute), inherit: true)
            .Concat(action.ControllerTypeInfo.GetCustomAttributes(typeof(ApiAccessAttribute), inherit: true))
            .OfType<ApiAccessAttribute>()
            .FirstOrDefault())?.Level;

    /// <summary>Доступ, который применяет конвейер авторизации по метаданным конечной точки.</summary>
    private static ApiAccessLevel? AppliedAccess(Endpoint endpoint)
    {
        var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        var administrative = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Any(data => data.Policy == ApiPolicies.Admin);
        return (anonymous, administrative) switch
        {
            (true, false) => ApiAccessLevel.Anonymous,
            (false, true) => ApiAccessLevel.Administrator,
            (false, false) => null,
            _ => throw new InvalidOperationException(
                $"{endpoint.DisplayName}: операция одновременно открытая и административная.")
        };
    }

    private static string Name(ApiAccessLevel? level) => level?.ToString() ?? "вошедший пользователь";
}
