using System.Net;
using System.Net.Http.Json;
using ParkMark.Coordination;
using ParkMark.Coordination.Offline;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// <c>404</c> — только объект, ID которого стоит в пути запроса. Не найденный объект не из пути — получатель из тела
/// или удалённый автор конфликта — ошибка ввода <c>400</c> с прежним кодом: так клиент отличает ошибку в форме от
/// удалённого объекта из адреса. Проверка ID сотрудника и регистрация проверяются на БД
/// (<see cref="IdentifyTests"/>, <see cref="SessionTests"/>).
/// </summary>
public sealed class NotFoundStatusTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    private const string Reason = "Проверка статуса";

    /// <summary>
    /// «Назначить место»: получателя из тела нет — <c>400 user_not_found</c>; места из пути нет — по-прежнему
    /// <c>404 spot_not_found</c>.
    /// </summary>
    [Theory]
    [InlineData(CoordinationErrorCodes.UserNotFound, HttpStatusCode.BadRequest)]
    [InlineData(CoordinationErrorCodes.SpotNotFound, HttpStatusCode.NotFound)]
    public async Task AssignStatusDependsOnWhereTheMissingObjectCameFrom(string code, HttpStatusCode status)
    {
        var (app, _) = application.WithFake<IAdminSpotCoordinator>(
            (_, _) => Task.FromResult(ScenarioResult<AdminSpotActionView>.Fail(code)));
        await using (app)
        {
            using var client = app.CreateAuthorizedClient(UserRole.Admin);

            using var response = await client.PostAsJsonAsync(
                $"/api/v1/admin/spots/{Guid.NewGuid()}/assign", new { targetUserId = Guid.NewGuid(), reason = Reason });

            await ApiProblemAssert.ReadAsync(response, status, code);
        }
    }

    /// <summary>
    /// Разрешение конфликта с исправлением <c>Assign</c>, когда автора конфликта уже нет, — <c>400 user_not_found</c>;
    /// конфликта из пути нет — по-прежнему <c>404 conflict_not_found</c>.
    /// </summary>
    [Theory]
    [InlineData(CoordinationErrorCodes.UserNotFound, HttpStatusCode.BadRequest)]
    [InlineData(CoordinationErrorCodes.ConflictNotFound, HttpStatusCode.NotFound)]
    public async Task ResolveStatusDependsOnWhereTheMissingObjectCameFrom(string code, HttpStatusCode status)
    {
        var (app, _) = application.WithFake<IConflictAdminCoordinator>(
            (_, _) => Task.FromResult(ScenarioResult<ConflictView>.Fail(code)));
        await using (app)
        {
            using var client = app.CreateAuthorizedClient(UserRole.Admin);

            using var response = await client.PostAsJsonAsync(
                $"/api/v1/admin/conflicts/{Guid.NewGuid()}/resolve", new { reason = Reason, correction = "Assign" });

            await ApiProblemAssert.ReadAsync(response, status, code);
        }
    }
}
