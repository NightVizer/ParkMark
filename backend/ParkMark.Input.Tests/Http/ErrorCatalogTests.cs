using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using ParkMark.Coordination;
using Microsoft.AspNetCore.Mvc;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Api.OpenApi;
using ParkMark.Input.Api.Results;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Http;

/// <summary>Каталог «код → HTTP-статус»: каждый код отказа координации доходит до клиента со своим статусом.</summary>
public sealed class ErrorCatalogTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    /// <summary>
    /// Ожидаемый статус каждого кода отказа координации, как его обещает контракт. <c>404</c> — только объект, ID
    /// которого стоит в пути запроса; не найденное значение из тела или query — <c>400</c>.
    /// </summary>
    public static TheoryData<string, HttpStatusCode> CoordinationCodes { get; } = new()
    {
        { CoordinationErrorCodes.ValidationFailed, HttpStatusCode.BadRequest },
        { CoordinationErrorCodes.WrongCurrentPassword, HttpStatusCode.BadRequest },
        { CoordinationErrorCodes.EmployeeNotFound, HttpStatusCode.BadRequest },
        { CoordinationErrorCodes.UserNotFound, HttpStatusCode.BadRequest },
        { CoordinationErrorCodes.Unauthenticated, HttpStatusCode.Unauthorized },
        { CoordinationErrorCodes.InvalidCredentials, HttpStatusCode.Unauthorized },
        { CoordinationErrorCodes.InvalidRefreshToken, HttpStatusCode.Unauthorized },
        { CoordinationErrorCodes.Forbidden, HttpStatusCode.Forbidden },
        { CoordinationErrorCodes.BookingNotFound, HttpStatusCode.NotFound },
        { CoordinationErrorCodes.SpotNotFound, HttpStatusCode.NotFound },
        { CoordinationErrorCodes.ConflictNotFound, HttpStatusCode.NotFound },
        { CoordinationErrorCodes.NotificationNotFound, HttpStatusCode.NotFound },
        { CoordinationErrorCodes.HistoryNotFound, HttpStatusCode.NotFound },
        { CoordinationErrorCodes.EmployeeAlreadyRegistered, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.LoginTaken, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.ActiveState, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.NoSpots, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.BookingAlreadyActive, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.AlreadyOccupying, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.ExtensionNotOffered, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.ExtensionAlreadyUsed, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.BookingNotActive, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.SpotNotFree, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.SpotUnavailable, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.SpotNotAllowed, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.NotYourSpot, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.NightCheckNotPending, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.MoveQuestionNotPending, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.TransitionNotAllowed, HttpStatusCode.Conflict },
        { CoordinationErrorCodes.ConflictAlreadyResolved, HttpStatusCode.Conflict }
    };

    /// <summary>Статическая проверка: в таблице выше есть каждый код отказа, объявленный координацией.</summary>
    [Fact]
    public void EveryCoordinationCodeIsCovered()
    {
        var declared = typeof(CoordinationErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Order(StringComparer.Ordinal);
        var covered = CoordinationCodes.Select(row => (string)row[0]).Order(StringComparer.Ordinal);

        Assert.Equal(declared, covered);
    }

    /// <summary>
    /// Статическая проверка: каждый код, объявленный у операции в <c>[ApiErrors]</c>, есть в каталоге и объявлен под тем
    /// статусом, который каталог отдаёт на самом деле. Документ OpenAPI не расходится с ответами.
    /// </summary>
    [Fact]
    public void DeclaredOperationErrorsMatchTheCatalog()
    {
        var mismatches = DeclaredErrors()
            .Where(declared => !ContractOnlyCodes.Contains(declared.Code))
            .Where(declared => !ApiErrorCatalog.TryGet(declared.Code, out var entry) || entry.Status != declared.Status)
            .Select(declared => $"{declared.Operation}: {declared.Status} {declared.Code}")
            .ToArray();

        Assert.Empty(mismatches);
    }

    /// <summary>
    /// Коды, объявленные в контракте с исходного эталона, которые координация не возвращает: у них нет строки в
    /// каталоге, а убрать их из документа — изменение API. <c>booking_active</c> у «Занял»: при действующей брони «Занял»
    /// отменяет её, а не отказывает (решение 26 координации от 12.12.2026; код из документа ещё не убран).
    /// </summary>
    private static readonly HashSet<string> ContractOnlyCodes = new(StringComparer.Ordinal) { "booking_active" };

    private static IEnumerable<(string Operation, int Status, string Code)> DeclaredErrors() =>
        typeof(ApiErrorCatalog).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type))
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .SelectMany(method => method.GetCustomAttributes<ApiErrorsAttribute>()
                .SelectMany(errors => errors.Codes.Select(code =>
                    ($"{method.DeclaringType!.Name}.{method.Name}", errors.StatusCode, code))));

    /// <summary>Отказ сценария с кодом приходит клиенту ApiProblem со статусом из каталога и тем же кодом.</summary>
    [Theory]
    [MemberData(nameof(CoordinationCodes))]
    public async Task DenialCodeMapsToItsStatus(string code, HttpStatusCode status)
    {
        var (app, _) = application.WithFake<IAccountCoordinator>((_, _) => Task.FromResult(ScenarioResult.Fail(code)));
        await using (app)
        {
            using var client = app.CreateClient();

            using var response = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "EMP001" });

            await ApiProblemAssert.ReadAsync(response, status, code);
        }
    }
}
