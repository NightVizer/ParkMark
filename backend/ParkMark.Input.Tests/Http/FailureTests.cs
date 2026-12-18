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

    /// <summary>
    /// Необработанное исключение: <c>500 internal_error</c> без стека и текста исключения; событие журнала содержит
    /// тип и текст исключения с замаскированным паролем, без стека.
    /// </summary>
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
            Assert.Equal("строка подключения Host=db;Password=***", entry.Property("ExceptionMessage"));
            Assert.DoesNotContain("hunter2", entry.Everything);
            Assert.DoesNotContain(" at ", entry.Everything);
            Assert.Null(entry.Exception);
        }
    }

    /// <summary>
    /// Текст исключения в событии <c>api.unhandled</c>: значения паролей и токенов — пары «ключ=значение», поля JSON,
    /// заголовок Bearer и JWT — заменены на <c>***</c>, остальной текст сохранён.
    /// </summary>
    [Theory]
    [InlineData(
        "refresh token rejected: token=Zx9-abc.def_123; next",
        "refresh token rejected: token=***; next")]
    [InlineData(
        "{\"login\":\"EMP001\",\"newPassword\":\"Secret#123\"}",
        "{\"login\":\"EMP001\",\"newPassword\":\"***\"}")]
    [InlineData(
        "Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.c2lnbmF0dXJl rejected",
        "Authorization: Bearer *** rejected")]
    [InlineData(
        "refreshToken eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.c2lnbmF0dXJl expired",
        "refreshToken *** expired")]
    [InlineData(
        "пароль: Qwerty#1 не подходит",
        "пароль: *** не подходит")]
    public async Task UnhandledExceptionTextHasSecretsMasked(string message, string logged)
    {
        var entry = await LogUnhandledAsync(new InvalidOperationException(message));

        Assert.Equal(logged, entry.Property("ExceptionMessage"));
    }

    /// <summary>Текст исключения длиннее 500 символов обрезается до 500 с многоточием в конце.</summary>
    [Fact]
    public async Task LongUnhandledExceptionTextIsTruncated()
    {
        var entry = await LogUnhandledAsync(new InvalidOperationException(new string('x', 2000)));

        Assert.Equal(new string('x', 499) + "…", entry.Property("ExceptionMessage"));
    }

    private async Task<RecordedLogEntry> LogUnhandledAsync(Exception exception)
    {
        var log = new RecordingLoggerProvider();
        var (app, _) = application.WithFake<IAccountCoordinator>((_, _) => throw exception, log);
        await using (app)
        {
            using var client = app.CreateClient();
            using var response = await client.PostAsJsonAsync("/api/v1/auth/identify", new { employeeId = "EMP001" });

            var text = await response.Content.ReadAsStringAsync();
            await ApiProblemAssert.ReadAsync(response, HttpStatusCode.InternalServerError, "internal_error");
            Assert.DoesNotContain(exception.Message, text);
            return await log.WaitForAsync(e => e.Property("EventCode") == "api.unhandled");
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
