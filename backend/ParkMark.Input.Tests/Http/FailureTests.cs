using System.Net;
using System.Net.Http.Json;
using ParkMark.Coordination;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Http;

/// <summary>Сбой и непредусмотренный отказ дают <c>500 internal_error</c> без подробностей и событие журнала.</summary>
public sealed class FailureTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    private const string SecretDetail = "строка подключения Host=db;Password=hunter2";

    /// <summary>Необработанное исключение: <c>500 internal_error</c> без стека и текста исключения, событие журнала.</summary>
    [Fact]
    public async Task UnhandledExceptionBecomesInternalErrorWithoutDetails()
    {
        var log = new RecordingLoggerProvider();
        var (app, _) = application.WithFake<IAccountCoordinator>(
            (_, _) => throw new InvalidOperationException(SecretDetail), log);
        await using (app)
        {
            using var client = app.CreateClient();

            using var response = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "EMP001" });

            var text = await response.Content.ReadAsStringAsync();
            var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.InternalServerError, "internal_error");
            Assert.DoesNotContain(SecretDetail, text);
            Assert.DoesNotContain("InvalidOperationException", text);
            Assert.DoesNotContain(" at ", text);

            var entry = await log.WaitForAsync(e => e.Property("EventCode") == "api.unhandled");
            Assert.Equal(problem.TraceId, entry.Property("TraceId"));
            Assert.Equal("POST /api/v1/auth/identify", entry.Property("Operation"));
            Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Error, entry.Level);
            Assert.Equal(typeof(InvalidOperationException).FullName, entry.Property("ExceptionType"));
            Assert.DoesNotContain(SecretDetail, entry.Everything);
        }
    }

    /// <summary>Код отказа, которого нет в каталоге: <c>500 internal_error</c> и событие журнала с этим кодом.</summary>
    [Fact]
    public async Task UnknownDenialCodeBecomesInternalError()
    {
        var log = new RecordingLoggerProvider();
        var (app, _) = application.WithFake<IAccountCoordinator>(
            (_, _) => Task.FromResult(ScenarioResult.Fail("mystery_code")), log);
        await using (app)
        {
            using var client = app.CreateClient();

            using var response = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "EMP001" });

            var text = await response.Content.ReadAsStringAsync();
            var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.InternalServerError, "internal_error");
            Assert.DoesNotContain("mystery_code", text);

            var entry = await log.WaitForAsync(e => e.Property("EventCode") == "api.unknown-code");
            Assert.Equal("mystery_code", entry.Property("Code"));
            Assert.Equal(problem.TraceId, entry.Property("TraceId"));
        }
    }
}
