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
    /// Текст исключения в событии <c>api.unhandled</c>: значения паролей и токенов — пары «ключ=значение» (значение до
    /// <c>;</c>, <c>&amp;</c> или конца строки), «ключ: значение», поля JSON с любыми кавычками, заголовок Bearer, JWT и
    /// длинные непрозрачные токены вроде refresh-токена — заменены на <c>***</c>; GUID и остальной текст сохранены.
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
    [InlineData(
        "Host=db;Password=my secret,1;Port=5432",
        "Host=db;Password=***;Port=5432")]
    [InlineData(
        "{'password': 'x'}",
        "{'password': '***'}")]
    [InlineData(
        "{\"password\":\"pa\\\"ss\",\"login\":\"EMP001\"}",
        "{\"password\":\"***\",\"login\":\"EMP001\"}")]
    [InlineData(
        "refresh token Zx9_abcdefghijklmnopqrstuvwxyz-0123456789AB not found",
        "refresh token *** not found")]
    [InlineData(
        "spot 1203404e-0211-4e90-a0c4-151a2013bf53 of ParkMark.Coordination.ParkingActions.ParkingDayCoordinator",
        "spot 1203404e-0211-4e90-a0c4-151a2013bf53 of ParkMark.Coordination.ParkingActions.ParkingDayCoordinator")]
    public async Task UnhandledExceptionTextHasSecretsMasked(string message, string logged)
    {
        var entry = await LogUnhandledAsync(new InvalidOperationException(message));

        Assert.Equal(logged, entry.Property("ExceptionMessage"));
    }

    /// <summary>
    /// Текст исключения длиннее 500 символов обрезается до 500 с многоточием в конце; суррогатная пара на границе
    /// не разрезается.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task LongUnhandledExceptionTextIsTruncated(int shift)
    {
        var prefix = new string('ж', 497 + shift);
        var entry = await LogUnhandledAsync(new InvalidOperationException(prefix + "😀" + new string('ю', 2000)));

        var expected = shift == 0 ? prefix + "😀…" : prefix + "…";
        Assert.Equal(expected, entry.Property("ExceptionMessage"));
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
