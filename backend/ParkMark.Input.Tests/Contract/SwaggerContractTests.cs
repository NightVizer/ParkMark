using System.Text.Json;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Contract;

/// <summary>Использует фабрику тестового приложения для проверок Swagger и HTTP-контракта.</summary>
public sealed class SwaggerContractTests(ContractApplication application)
    : IClassFixture<ContractApplication>
{
    /// <summary>Проверяет доступность Swagger UI и наличие 40 операций в документе OpenAPI.</summary>
    [Fact]
    public async Task SwaggerUiAndOpenApiAreAvailable()
    {
        using var client = application.CreateClient();
        var html = await client.GetStringAsync("/swagger/index.html");
        Assert.Contains("ParkMark API", html);

        using var document = await GetOpenApiAsync(client);
        var paths = document.RootElement.GetProperty("paths");
        var operationCount = paths.EnumerateObject().Sum(path => path.Value.EnumerateObject().Count());
        Assert.Equal(40, operationCount);
    }

    /// <summary>Проверяет, что срок брони можно опустить или передать как <c>null</c> в схеме ответа.</summary>
    [Fact]
    public async Task BookingDeadlineMayBeOmittedOrNull()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var schema = document.RootElement.GetProperty("components").GetProperty("schemas")
            .GetProperty("BookingResponse");

        Assert.DoesNotContain(schema.GetProperty("required").EnumerateArray(),
            field => field.GetString() == "deadlineAt");
        var deadline = schema.GetProperty("properties").GetProperty("deadlineAt");
        Assert.Contains(deadline.GetProperty("type").EnumerateArray(), type => type.GetString() == "null");
        Assert.Equal("date-time", deadline.GetProperty("format").GetString());
    }

    /// <summary>Проверяет публичность операции идентификации, её схему запроса и отсутствие ответа заглушки <c>501</c>.</summary>
    [Fact]
    public async Task IdentificationIsPublicAndNoLongerAStub()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths")
            .GetProperty("/api/v1/auth/identify").GetProperty("post");

        Assert.False(operation.TryGetProperty("security", out _));
        var body = operation.GetProperty("requestBody");
        Assert.True(body.GetProperty("required").GetBoolean());
        Assert.Equal("application/json", Assert.Single(body.GetProperty("content").EnumerateObject()).Name);
        var responses = operation.GetProperty("responses");
        Assert.False(responses.GetProperty("204").TryGetProperty("content", out _));
        Assert.False(responses.TryGetProperty("501", out _));
    }

    /// <summary>Проверяет коды конфликтов при создании брони и ссылку на общую схему ошибки.</summary>
    [Fact]
    public async Task BookingConflictsExposeEveryReasonAndTheSameProblemSchema()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths")
            .GetProperty("/api/v1/bookings").GetProperty("post");

        Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        var conflict = operation.GetProperty("responses").GetProperty("409");
        var description = conflict.GetProperty("description").GetString();
        Assert.Contains("no_spots", description);
        Assert.Contains("booking_already_active", description);
        Assert.Contains("already_occupying", description);
        Assert.Contains("alternativeAddress", description);
        var schema = conflict.GetProperty("content").GetProperty("application/problem+json").GetProperty("schema");
        Assert.Equal("#/components/schemas/ApiProblem", schema.GetProperty("$ref").GetString());
    }

    /// <summary>Проверяет, что операции обновления токенов и смены пароля документируют ответ с новой парой токенов.</summary>
    [Theory]
    [InlineData("/api/v1/auth/refresh", "post")]
    [InlineData("/api/v1/me/password", "put")]
    public async Task TokenRotationDocumentsTheNewTokenPair(string path, string method)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var schema = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method)
            .GetProperty("responses").GetProperty("200").GetProperty("content")
            .GetProperty("application/json").GetProperty("schema");

        Assert.Equal("#/components/schemas/TokenPairResponse", schema.GetProperty("$ref").GetString());
    }

    /// <summary>Проверяет строковые значения фильтра конфликтов и требование роли администратора в OpenAPI.</summary>
    [Fact]
    public async Task AdminConflictFilterUsesTheDocumentedStringsAndRequiresAdministratorRole()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths")
            .GetProperty("/api/v1/admin/conflicts").GetProperty("get");

        Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.Contains("Требуется роль администратора", operation.GetProperty("description").GetString());
        var state = Assert.Single(operation.GetProperty("parameters").EnumerateArray(),
            parameter => parameter.GetProperty("name").GetString() == "state");
        Assert.Equal("query", state.GetProperty("in").GetString());

        var schema = document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("ConflictState");
        Assert.Equal("string", schema.GetProperty("type").GetString());
        Assert.Equal(["open", "resolved"], schema.GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
    }

    /// <summary>
    /// Операции входа и сеанса подключены: ответа <c>501</c> нет; регистрация объявляет <c>409 login_taken</c>,
    /// проверка ID — <c>429</c>; профиль требует access-токен, остальные — нет: выход работает и с истёкшим токеном.
    /// </summary>
    [Theory]
    [InlineData("/api/v1/auth/register", "post", false)]
    [InlineData("/api/v1/auth/login", "post", false)]
    [InlineData("/api/v1/auth/refresh", "post", false)]
    [InlineData("/api/v1/auth/logout", "post", false)]
    [InlineData("/api/v1/me", "get", true)]
    public async Task SessionOperationsAreConnected(string path, string method, bool secured)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);

        Assert.False(operation.GetProperty("responses").TryGetProperty("501", out _));
        Assert.Equal(secured, operation.TryGetProperty("security", out _));
    }

    /// <summary>Коды, которые операции входа реально возвращают, объявлены в документе.</summary>
    [Theory]
    [InlineData("/api/v1/auth/register", "409", "login_taken")]
    [InlineData("/api/v1/auth/identify", "429", "too_many_requests")]
    [InlineData("/api/v1/auth/login", "429", "too_many_requests")]
    [InlineData("/api/v1/auth/refresh", "429", "too_many_requests")]
    public async Task ReturnedErrorCodesAreDeclared(string path, string status, string code)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var response = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty("post")
            .GetProperty("responses").GetProperty(status);

        Assert.Contains($"`{code}`", response.GetProperty("description").GetString());
    }

    /// <summary>
    /// <c>404</c> — только объект, ID которого стоит в пути: не найденный ID сотрудника или получатель из тела
    /// объявлены под <c>400</c>, а не под <c>404</c>.
    /// </summary>
    [Theory]
    [InlineData("/api/v1/auth/identify", "employee_not_found")]
    [InlineData("/api/v1/auth/register", "employee_not_found")]
    [InlineData("/api/v1/admin/spots/{spotId}/assign", "user_not_found")]
    [InlineData("/api/v1/admin/conflicts/{historyId}/resolve", "user_not_found")]
    public async Task ValueFromBodyThatIsNotFoundIsDeclaredAsBadRequest(string path, string code)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var responses = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty("post")
            .GetProperty("responses");

        Assert.Contains($"`{code}`", responses.GetProperty("400").GetProperty("description").GetString());
        Assert.False(
            responses.TryGetProperty("404", out var notFound) &&
            notFound.GetProperty("description").GetString()!.Contains($"`{code}`"));
    }

    /// <summary>Роль и метки профиля — строковые перечисления с именами значений модели.</summary>
    [Fact]
    public async Task ProfileRoleAndTagsAreStringEnums()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        var properties = schemas.GetProperty("ProfileResponse").GetProperty("properties");

        Assert.Equal(["Employee", "Admin"], EnumValues(schemas, properties.GetProperty("role")));
        Assert.Equal(["Disability", "ElectricVehicle"], EnumValues(schemas, properties.GetProperty("tags").GetProperty("items")));
    }

    /// <summary>Операции профиля и поиска сотрудников подключены: ответа <c>501</c> нет, все требуют access-токен.</summary>
    [Theory]
    [InlineData("/api/v1/me/password", "put")]
    [InlineData("/api/v1/me/login", "put")]
    [InlineData("/api/v1/me/tags/{tag}", "put")]
    [InlineData("/api/v1/me/tags/{tag}", "delete")]
    [InlineData("/api/v1/admin/users/search", "post")]
    public async Task ProfileAndUserSearchOperationsAreConnected(string path, string method)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);

        Assert.False(operation.GetProperty("responses").TryGetProperty("501", out _));
        Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
    }

    /// <summary>
    /// У меток объявлены <c>409 active_state</c> и <c>400 validation_failed</c>, а параметр <c>{tag}</c> — строковое
    /// перечисление меток.
    /// </summary>
    [Theory]
    [InlineData("put")]
    [InlineData("delete")]
    public async Task TagOperationsDeclareActiveStateAndTagEnum(string method)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths").GetProperty("/api/v1/me/tags/{tag}").GetProperty(method);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        var responses = operation.GetProperty("responses");
        Assert.Contains("`active_state`", responses.GetProperty("409").GetProperty("description").GetString());
        Assert.Contains("`validation_failed`", responses.GetProperty("400").GetProperty("description").GetString());
        var tag = Assert.Single(operation.GetProperty("parameters").EnumerateArray());
        Assert.Equal("tag", tag.GetProperty("name").GetString());
        Assert.Equal(["Disability", "ElectricVehicle"], EnumValues(schemas, tag.GetProperty("schema")));
    }

    /// <summary>Сотрудник в поиске: роль и метки — те же строковые перечисления, что в профиле.</summary>
    [Fact]
    public async Task UserSummaryRoleAndTagsAreStringEnums()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        var properties = schemas.GetProperty("UserSummaryResponse").GetProperty("properties");

        Assert.Equal(["Employee", "Admin"], EnumValues(schemas, properties.GetProperty("role")));
        Assert.Equal(["Disability", "ElectricVehicle"], EnumValues(schemas, properties.GetProperty("tags").GetProperty("items")));
    }

    /// <summary>Карта и действия над местом подключены: ответа <c>501</c> нет, все требуют access-токен.</summary>
    [Theory]
    [InlineData("/api/v1/parking/map", "get")]
    [InlineData("/api/v1/spots/{spotId}/occupy", "post")]
    [InlineData("/api/v1/spots/{spotId}/release", "post")]
    [InlineData("/api/v1/spots/{spotId}/night-check", "post")]
    [InlineData("/api/v1/spots/{spotId}/move-answer", "post")]
    public async Task MapAndSpotOperationsAreConnected(string path, string method)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);

        Assert.False(operation.GetProperty("responses").TryGetProperty("501", out _));
        Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
    }

    /// <summary>
    /// Статус места на карте и в ссылке на место — строковое перечисление статусов места; результат «Занял»,
    /// «Освободить» и офлайн-события — строковое перечисление результатов синхронизации.
    /// </summary>
    [Fact]
    public async Task SpotStatusAndSyncResultAreStringEnums()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        string[] statuses = ["Free", "Occupied", "Unavailable", "Mutual", "Questioned"];
        Assert.Equal(statuses, EnumValues(schemas, schemas.GetProperty("SpotDto").GetProperty("properties").GetProperty("status")));
        Assert.Equal(statuses, EnumValues(schemas, schemas.GetProperty("SpotRefDto").GetProperty("properties").GetProperty("status")));
        string[] results = ["Accepted", "Rejected", "Conflict"];
        Assert.Equal(results, EnumValues(schemas, schemas.GetProperty("OccupancyResultResponse").GetProperty("properties").GetProperty("result")));
        Assert.Equal(results, EnumValues(schemas, schemas.GetProperty("OfflineEventResultDto").GetProperty("properties").GetProperty("result")));
    }

    /// <summary>Операции брони подключены: ответа <c>501</c> нет, все требуют access-токен.</summary>
    [Theory]
    [InlineData("/api/v1/bookings", "post")]
    [InlineData("/api/v1/bookings/current", "get")]
    [InlineData("/api/v1/bookings/{bookingId}/extend", "post")]
    [InlineData("/api/v1/bookings/{bookingId}/arrive", "post")]
    [InlineData("/api/v1/bookings/{bookingId}", "delete")]
    public async Task BookingOperationsAreConnected(string path, string method)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);

        Assert.False(operation.GetProperty("responses").TryGetProperty("501", out _));
        Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
    }

    /// <summary>Статус брони — строковое перечисление статусов брони (в ответах брони и в своей брони на карте).</summary>
    [Fact]
    public async Task BookingStatusIsStringEnum()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        Assert.Equal(
            ["Active", "ExtensionOffered", "Assigned", "Completed", "Cancelled", "Expired"],
            EnumValues(schemas, schemas.GetProperty("BookingResponse").GetProperty("properties").GetProperty("status")));
    }

    /// <summary>Операции уведомлений и push-подписки подключены: ответа <c>501</c> нет, все требуют access-токен.</summary>
    [Theory]
    [InlineData("/api/v1/notifications", "get")]
    [InlineData("/api/v1/notifications/unread-count", "get")]
    [InlineData("/api/v1/notifications/{notificationId}", "get")]
    [InlineData("/api/v1/notifications/{notificationId}/read", "post")]
    [InlineData("/api/v1/push/public-key", "get")]
    [InlineData("/api/v1/push/subscription", "put")]
    [InlineData("/api/v1/push/subscription/revoke", "post")]
    public async Task NotificationOperationsAreConnected(string path, string method)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);

        Assert.False(operation.GetProperty("responses").TryGetProperty("501", out _));
        Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
    }

    /// <summary>Тип уведомления — строковое перечисление восьми типов уведомлений.</summary>
    [Fact]
    public async Task NotificationTypeIsStringEnum()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        Assert.Equal(
            ["BookingReminder", "BookingExtensionOffered", "BookingEnded", "NightConfirmationRequested",
                "MoveRequested", "SpotReleased", "ConflictDetected", "ConflictResolved"],
            EnumValues(schemas, schemas.GetProperty("NotificationResponse").GetProperty("properties").GetProperty("type")));
    }

    /// <summary>
    /// Действия администратора над местом, история и аналитика подключены: ответа <c>501</c> нет, все требуют
    /// access-токен.
    /// </summary>
    [Theory]
    [InlineData("/api/v1/admin/spots/{spotId}/close", "post")]
    [InlineData("/api/v1/admin/spots/{spotId}/reopen", "post")]
    [InlineData("/api/v1/admin/spots/{spotId}/release", "post")]
    [InlineData("/api/v1/admin/spots/{spotId}/assign", "post")]
    [InlineData("/api/v1/admin/parking/release-all", "post")]
    [InlineData("/api/v1/admin/history/search", "post")]
    [InlineData("/api/v1/admin/history/{historyId}", "get")]
    [InlineData("/api/v1/admin/analytics/occupancy", "get")]
    [InlineData("/api/v1/admin/analytics/requests", "get")]
    public async Task AdminSpotHistoryAndAnalyticsOperationsAreConnected(string path, string method)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);

        Assert.False(operation.GetProperty("responses").TryGetProperty("501", out _));
        Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
    }

    /// <summary>Тип действия, исход и вид записи истории — строковые перечисления.</summary>
    [Fact]
    public async Task HistoryActionTypeStatusAndDetailKindAreStringEnums()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        var properties = schemas.GetProperty("HistoryItemResponse").GetProperty("properties");

        Assert.Equal(
            ["BookingCreated", "BookingExtensionOffered", "BookingExtended", "BookingAssigned", "BookingCancelled",
                "BookingExpired", "BookingCompleted", "SpotOccupied", "SpotReleased", "NightQuestioned",
                "NightConfirmed", "OfflineConflictDetected", "OfflineConflictResolved", "AdminCorrection"],
            EnumValues(schemas, properties.GetProperty("actionType")));
        Assert.Equal(["Succeeded", "Rejected", "Conflict"], EnumValues(schemas, properties.GetProperty("status")));
        Assert.Equal(["Booking", "OccupancyEvent", "AdminAction"], EnumValues(schemas, properties.GetProperty("detailKind")));
    }

    /// <summary>Офлайн-пакет и разбор конфликтов требуют access-токен; отсутствие <c>501</c> проверяет <see cref="NoOperationIsAStub"/>.</summary>
    [Theory]
    [InlineData("/api/v1/offline-sync", "post")]
    [InlineData("/api/v1/admin/conflicts", "get")]
    [InlineData("/api/v1/admin/conflicts/{historyId}/resolve", "post")]
    public async Task OfflineAndConflictOperationsRequireAccessToken(string path, string method)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);

        Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
    }

    /// <summary>«Занял» / «Освободить» офлайн-действия и конфликта — строковое перечисление «Занял» / «Освободить».</summary>
    [Fact]
    public async Task OfflineAndConflictActionIsStringEnum()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        Assert.Equal(["Occupy", "Release"], EnumValues(schemas, schemas.GetProperty("OfflineEventDto").GetProperty("properties").GetProperty("action")));
        Assert.Equal(["Occupy", "Release"], EnumValues(schemas, schemas.GetProperty("ConflictResponse").GetProperty("properties").GetProperty("action")));
    }

    /// <summary>Разрешение конфликта объявляет коды, которые координация возвращает при исправлении места.</summary>
    [Theory]
    [InlineData("404", "conflict_not_found")]
    [InlineData("400", "user_not_found")]
    [InlineData("409", "conflict_already_resolved")]
    [InlineData("409", "transition_not_allowed")]
    [InlineData("409", "spot_not_allowed")]
    public async Task ConflictResolutionDeclaresCorrectionErrors(string status, string code)
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);
        var response = document.RootElement.GetProperty("paths").GetProperty("/api/v1/admin/conflicts/{historyId}/resolve")
            .GetProperty("post").GetProperty("responses").GetProperty(status);

        Assert.Contains($"`{code}`", response.GetProperty("description").GetString());
    }

    /// <summary>
    /// Заглушек не осталось: ни одна операция не объявляет <c>501</c>, описание документа о заглушках не говорит.
    /// </summary>
    [Fact]
    public async Task NoOperationIsAStub()
    {
        using var client = application.CreateClient();
        using var document = await GetOpenApiAsync(client);

        var stubs = document.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject()
                .Where(operation => operation.Value.GetProperty("responses").TryGetProperty("501", out _))
                .Select(operation => $"{operation.Name} {path.Name}"))
            .ToArray();
        Assert.Empty(stubs);
        var description = document.RootElement.GetProperty("info").GetProperty("description").GetString()!;
        Assert.DoesNotContain("заглуш", description, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("501", description);
    }

    private static IEnumerable<string?> EnumValues(JsonElement schemas, JsonElement schema)
    {
        if (schema.TryGetProperty("$ref", out var reference))
            schema = schemas.GetProperty(reference.GetString()!.Split('/')[^1]);
        Assert.Equal("string", schema.GetProperty("type").GetString());
        return schema.GetProperty("enum").EnumerateArray().Select(value => value.GetString()).ToArray();
    }

    /// <summary>Запрашивает документ OpenAPI у тестового приложения и разбирает его как JSON.</summary>
    private static async Task<JsonDocument> GetOpenApiAsync(HttpClient client) =>
        JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
}
