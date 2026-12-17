using System.Net;
using System.Text;
using ParkMark.Coordination.Accounts;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// Неверная структура запроса даёт <c>400 validation_failed</c> с путями полей, а координация не вызывается.
/// </summary>
public sealed class ValidationTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    private const string SecretValue = "Пароль-Иванов-123";

    /// <summary>
    /// Отсутствующее, <c>null</c> или нестроковое обязательное поле: ошибка по пути поля в camelCase, без введённого
    /// значения, координатор не вызван.
    /// </summary>
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"employeeId":null}""")]
    [InlineData("""{"employeeId":123}""")]
    [InlineData("""{"employeeId":{"nested":"Пароль-Иванов-123"}}""")]
    public async Task WrongRequiredFieldIsReportedByItsPath(string body)
    {
        var (app, fake) = application.WithFake<IAccountCoordinator>((_, _) => throw new InvalidOperationException());
        await using (app)
        {
            using var client = app.CreateClient();
            using var response = await PostJsonAsync(client, "/api/v1/auth/identify", body);

            var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
            var errors = Assert.IsType<Dictionary<string, string[]>>(problem.Errors);
            var messages = Assert.Single(errors).Value;
            Assert.Equal("employeeId", Assert.Single(errors).Key);
            Assert.NotEmpty(messages);
            Assert.DoesNotContain(errors.Values.SelectMany(m => m), message => message.Contains(SecretValue));
            Assert.DoesNotContain(errors.Values.SelectMany(m => m), message => message.Contains("System."));
            Assert.Empty(fake.Calls);
        }
    }

    /// <summary>Пропущенное поле называется пропущенным, а не неверным.</summary>
    [Fact]
    public async Task MissingFieldIsReportedAsMissing()
    {
        using var client = application.CreateClient();

        using var response = await PostJsonAsync(client, "/api/v1/auth/identify", "{}");

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        var missing = Assert.Single(Assert.IsType<Dictionary<string, string[]>>(problem.Errors)["employeeId"]);
        using var wrongType = await PostJsonAsync(client, "/api/v1/auth/identify", """{"employeeId":123}""");
        var wrong = await ApiProblemAssert.ReadAsync(wrongType, HttpStatusCode.BadRequest, "validation_failed");
        Assert.NotEqual(missing, Assert.Single(wrong.Errors!["employeeId"]));
    }

    /// <summary>Битый JSON — <c>400 validation_failed</c>, сообщение без кусков тела и имён типов.</summary>
    [Theory]
    [InlineData("""{"employeeId":""")]
    [InlineData("""{"employeeId":"Пароль-Иванов-123",}""")]
    [InlineData("not json Пароль-Иванов-123")]
    public async Task BrokenJsonIsValidationFailure(string body)
    {
        var (app, fake) = application.WithFake<IAccountCoordinator>((_, _) => throw new InvalidOperationException());
        await using (app)
        {
            using var client = app.CreateClient();
            using var response = await PostJsonAsync(client, "/api/v1/auth/identify", body);

            var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
            var messages = Assert.IsType<Dictionary<string, string[]>>(problem.Errors).Values.SelectMany(m => m).ToArray();
            Assert.NotEmpty(messages);
            Assert.DoesNotContain(messages, message => message.Contains(SecretValue));
            Assert.DoesNotContain(messages, message => message.Contains("System."));
            Assert.Empty(fake.Calls);
        }
    }

    /// <summary>
    /// Тело не JSON по заголовку (<c>text/plain</c> или без <c>Content-Type</c>) — тот же <c>400 validation_failed</c>, что
    /// и битый JSON, а не пустой <c>415</c>; координатор не вызван.
    /// </summary>
    [Theory]
    [InlineData("text/plain")]
    [InlineData(null)]
    public async Task NonJsonBodyIsValidationFailure(string? mediaType)
    {
        var (app, fake) = application.WithFake<IAccountCoordinator>((_, _) => throw new InvalidOperationException());
        await using (app)
        {
            using var client = app.CreateClient();
            using var content = new StringContent("""{"employeeId":"EMP001"}""", Encoding.UTF8);
            content.Headers.ContentType = mediaType is null ? null : new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);

            using var response = await client.PostAsync("/api/v1/auth/identify", content);

            var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
            Assert.Equal(["$"], Assert.IsType<Dictionary<string, string[]>>(problem.Errors).Keys);
            Assert.Empty(fake.Calls);
        }
    }

    /// <summary>Обязательное поле-значение (число, GUID, дата) пропущено во вложенном элементе — путь с индексом.</summary>
    [Fact]
    public async Task MissingNestedValueFieldIsReportedWithIndexedPath()
    {
        const string body = """
            {"events":[
              {"clientEventId":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","sequence":1,"action":"Occupy",
               "spotId":"6f9619ff-8b86-d011-b42d-00cf4fc964fe","deviceCreatedAt":"2026-12-14T06:00:00Z"},
              {"clientEventId":"6f9619ff-8b86-d011-b42d-00cf4fc964fd","action":"Release",
               "spotId":"6f9619ff-8b86-d011-b42d-00cf4fc964fe","deviceCreatedAt":"2026-12-14T06:05:00Z"}
            ]}
            """;
        using var client = application.CreateAuthorizedClient();

        using var response = await PostJsonAsync(client, "/api/v1/offline-sync", body);

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        var errors = Assert.IsType<Dictionary<string, string[]>>(problem.Errors);
        Assert.Equal(["events[1].sequence"], errors.Keys);
    }

    /// <summary>Неверный GUID в маршруте — <c>400 validation_failed</c> с именем параметра.</summary>
    [Fact]
    public async Task MalformedRouteGuidIsValidationFailure()
    {
        using var client = application.CreateAuthorizedClient();

        using var response = await client.GetAsync("/api/v1/notifications/not-a-guid");

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        var errors = Assert.IsType<Dictionary<string, string[]>>(problem.Errors);
        Assert.Equal(["notificationId"], errors.Keys);
    }

    /// <summary>
    /// Перечисление в теле — только имя значения: число или неизвестное имя дают <c>400 validation_failed</c> по
    /// пути поля.
    /// </summary>
    [Theory]
    [InlineData("""{"reason":"Проверка","correction":2}""")]
    [InlineData("""{"reason":"Проверка","correction":"Demolish"}""")]
    public async Task EnumValueMustBeKnownName(string body)
    {
        using var client = application.CreateAuthorizedClient(ParkMark.Models.UserRole.Admin);

        using var response = await PostJsonAsync(
            client, "/api/v1/admin/conflicts/6f9619ff-8b86-d011-b42d-00cf4fc964ff/resolve", body);

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(["correction"], Assert.IsType<Dictionary<string, string[]>>(problem.Errors).Keys);
    }

    /// <summary>
    /// Неизвестное или числовое <c>action</c> элемента офлайн-пакета — <c>400 validation_failed</c> с путём этого
    /// элемента; пакет не уходит в координацию.
    /// </summary>
    [Theory]
    [InlineData("\"Park\"")]
    [InlineData("1")]
    public async Task UnknownOfflineActionIsReportedWithElementPath(string action)
    {
        var body = $$"""
            {"events":[
              {"clientEventId":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","sequence":1,"action":"Occupy",
               "spotId":"6f9619ff-8b86-d011-b42d-00cf4fc964fe","deviceCreatedAt":"2026-12-14T06:00:00Z"},
              {"clientEventId":"6f9619ff-8b86-d011-b42d-00cf4fc964fd","sequence":2,"action":{{action}},
               "spotId":"6f9619ff-8b86-d011-b42d-00cf4fc964fe","deviceCreatedAt":"2026-12-14T06:05:00Z"}
            ]}
            """;
        var (app, fake) = application.WithFake<ParkMark.Coordination.Offline.IOfflineSyncCoordinator>(
            (method, _) => throw new InvalidOperationException($"Вызов {method.Name} не ожидался."));
        using (app)
        {
            using var client = app.CreateAuthorizedClient();

            using var response = await PostJsonAsync(client, "/api/v1/offline-sync", body);

            var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
            Assert.Equal(["events[1].action"], Assert.IsType<Dictionary<string, string[]>>(problem.Errors).Keys);
            Assert.Empty(fake.Calls);
        }
    }

    /// <summary>
    /// Новый пароль из одних пробелов отклоняется по полю <c>newPassword</c> до координации; введённые значения в
    /// ответ не попадают.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" \\t\\n ")]
    public async Task BlankNewPasswordIsRejectedBeforeCoordination(string newPassword)
    {
        var (app, fake) = application.WithFake<IAccountCoordinator>((_, _) => throw new InvalidOperationException());
        await using (app)
        {
            using var client = app.CreateAuthorizedClient();
            using var content = new StringContent(
                $$"""{"currentPassword":"{{SecretValue}}","newPassword":"{{newPassword}}","refreshToken":"token"}""",
                Encoding.UTF8,
                "application/json");

            using var response = await client.PutAsync("/api/v1/me/password", content);

            var text = await response.Content.ReadAsStringAsync();
            var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
            Assert.Equal(["newPassword"], problem.Errors!.Keys);
            Assert.DoesNotContain(SecretValue, text);
            Assert.Empty(fake.Calls);
        }
    }

    private static async Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string path, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        return await client.PostAsync(path, content);
    }
}
