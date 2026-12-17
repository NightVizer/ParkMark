using System.Net;
using System.Net.Http.Json;
using ParkMark.Coordination;
using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Offline;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// <c>404</c> — только объект, ID которого стоит в пути запроса. Не найденное значение из тела — ошибка ввода
/// <c>400</c> с прежним кодом: так клиент отличает ошибку в форме от удалённого объекта.
/// </summary>
public sealed class NotFoundStatusTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    private const string Reason = "Проверка статуса";

    /// <summary>Неизвестный ID сотрудника из тела «Проверить ID» — <c>400 employee_not_found</c>.</summary>
    [Fact]
    public async Task IdentifyWithUnknownEmployeeIsBadRequest()
    {
        var (app, _) = application.WithFake<IAccountCoordinator>(Denies(CoordinationErrorCodes.EmployeeNotFound));
        await using (app)
        {
            using var client = app.CreateClient();

            using var response = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "NOBODY" });

            await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "employee_not_found");
        }
    }

    /// <summary>Неизвестный ID сотрудника из тела регистрации — <c>400 employee_not_found</c>.</summary>
    [Fact]
    public async Task RegisterWithUnknownEmployeeIsBadRequest()
    {
        var (app, _) = application.WithFake<IAccountCoordinator>(Denies(CoordinationErrorCodes.EmployeeNotFound));
        await using (app)
        {
            using var client = app.CreateClient();

            using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
            {
                employeeId = "NOBODY",
                password = TestSessions.Password,
                firstName = "Тест",
                lastName = "Тестов"
            });

            await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "employee_not_found");
        }
    }

    /// <summary>
    /// «Назначить место»: получателя из тела нет — <c>400 user_not_found</c>; места из пути нет — по-прежнему
    /// <c>404 spot_not_found</c>.
    /// </summary>
    [Theory]
    [InlineData(CoordinationErrorCodes.UserNotFound, HttpStatusCode.BadRequest)]
    [InlineData(CoordinationErrorCodes.SpotNotFound, HttpStatusCode.NotFound)]
    public async Task AssignStatusDependsOnWhereTheMissingObjectCameFrom(string code, HttpStatusCode status)
    {
        var (app, _) = application.WithFake<IAdminSpotCoordinator>(Denies(code));
        await using (app)
        {
            using var client = app.CreateAuthorizedClient(UserRole.Admin);

            using var response = await client.PostAsJsonAsync(
                $"/api/v1/admin/spots/{Guid.NewGuid()}/assign", new { targetUserId = Guid.NewGuid(), reason = Reason });

            await ApiProblemAssert.ReadAsync(response, status, code);
        }
    }

    /// <summary>
    /// Разрешение конфликта с «Закрепить» за удалённым автором — <c>400 user_not_found</c>; конфликта из пути нет —
    /// по-прежнему <c>404 conflict_not_found</c>.
    /// </summary>
    [Theory]
    [InlineData(CoordinationErrorCodes.UserNotFound, HttpStatusCode.BadRequest)]
    [InlineData(CoordinationErrorCodes.ConflictNotFound, HttpStatusCode.NotFound)]
    public async Task ResolveStatusDependsOnWhereTheMissingObjectCameFrom(string code, HttpStatusCode status)
    {
        var (app, _) = application.WithFake<IConflictAdminCoordinator>(Denies(code));
        await using (app)
        {
            using var client = app.CreateAuthorizedClient(UserRole.Admin);

            using var response = await client.PostAsJsonAsync(
                $"/api/v1/admin/conflicts/{Guid.NewGuid()}/resolve", new { reason = Reason, correction = "Assign" });

            await ApiProblemAssert.ReadAsync(response, status, code);
        }
    }

    /// <summary>
    /// Подделка, которая на любой вызов отвечает отказом <paramref name="code"/> того типа результата, который ждёт
    /// вызванный метод.
    /// </summary>
    private static Func<System.Reflection.MethodInfo, object?[]?, object?> Denies(string code) => (method, _) =>
    {
        var resultType = method.ReturnType.GetGenericArguments()[0];
        var result = resultType.GetMethod(nameof(ScenarioResult.Fail), [typeof(string)])!.Invoke(null, [code]);
        return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType).Invoke(null, [result]);
    };
}
