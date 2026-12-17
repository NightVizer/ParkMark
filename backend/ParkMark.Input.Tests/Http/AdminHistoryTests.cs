using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.Input.Security;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Поиск в истории и подробности записи через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class AdminHistoryTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string SearchPath = "/api/v1/admin/history/search";
    private const string Reason = "Машина мешает уборке";

    private InputTestApplication? _app;
    private ParkingSpot _spot = null!;
    private Guid _floorId;
    private Guid _otherFloorId;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _app = await InputTestApplication.StartAsync(database);
        _spot = new ParkingSpot("1-1");
        _floorId = await _app.AddFloorAsync("1", _spot);
        _otherFloorId = await _app.AddFloorAsync("2", new ParkingSpot("2-1"));
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Поиск по периоду, этажу и тексту находит запись действия администратора — <c>200</c>: ID из ответа действия,
    /// время, действие, исход и вид записи строками, место, статусы до и после, инициатор, причина. Чужой этаж и период
    /// после действия запись не находят.
    /// </summary>
    [Fact]
    public async Task SearchFindsAdministratorActionByPeriodFloorAndText()
    {
        using var client = App.CreateClient();
        var admin = await client.RegisterAsync("ADM001", "Админова", "Анна");
        var (historyId, _) = await ReleaseOccupiedSpotAsync(client, admin.AccessToken());
        var actedAt = App.Time.GetUtcNow();
        App.Time.Advance(TimeSpan.FromMinutes(5));

        var found = await SearchAsync(client, admin.AccessToken(), new
        {
            from = actedAt.AddMinutes(-1),
            to = actedAt.AddMinutes(1),
            floorId = _floorId,
            search = "1-1"
        });
        var otherFloor = await SearchAsync(client, admin.AccessToken(), new { floorId = _otherFloorId });
        var later = await SearchAsync(client, admin.AccessToken(), new { from = actedAt.AddMinutes(1) });

        var item = found["items"]!.AsArray().Single(entry => entry!["id"]!.GetValue<string>() == historyId.ToString())!;
        Assert.Equal(actedAt, item["createdAt"]!.GetTime());
        Assert.Equal("AdminCorrection", item["actionType"]!.GetValue<string>());
        Assert.Equal("Succeeded", item["status"]!.GetValue<string>());
        Assert.Equal("AdminAction", item["detailKind"]!.GetValue<string>());
        Assert.Equal(_spot.Id.ToString(), item["spot"]!["spotId"]!.GetValue<string>());
        Assert.Equal("1-1", item["spot"]!["number"]!.GetValue<string>());
        Assert.Equal(_floorId.ToString(), item["spot"]!["floorId"]!.GetValue<string>());
        Assert.Equal("Free", item["spot"]!["status"]!.GetValue<string>());
        Assert.Equal("Occupied", item["previousStatus"]!.GetValue<string>());
        Assert.Equal("Free", item["newStatus"]!.GetValue<string>());
        Assert.Equal(admin.UserId().ToString(), item["initiator"]!["id"]!.GetValue<string>());
        Assert.Equal("Админова Анна", item["initiator"]!["fullName"]!.GetValue<string>());
        Assert.Equal("Admin", item["initiator"]!["role"]!.GetValue<string>());
        Assert.Equal(Reason, item["reason"]!.GetValue<string>());
        Assert.Empty(otherFloor["items"]!.AsArray());
        Assert.Empty(later["items"]!.AsArray());
    }

    /// <summary>
    /// Поиск постранично: новые записи первыми, курсор ведёт на следующую страницу, у последней страницы курсора нет.
    /// </summary>
    [Fact]
    public async Task SearchIsPagedNewestFirst()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        var (historyId, _) = await ReleaseOccupiedSpotAsync(client, admin);

        var first = await SearchAsync(client, admin, new { limit = 1 });
        var second = await SearchAsync(client, admin, new { limit = 1, cursor = first["nextCursor"]!.GetValue<string>() });

        var newest = Assert.Single(first["items"]!.AsArray())!;
        Assert.Equal(historyId.ToString(), newest["id"]!.GetValue<string>());
        var older = Assert.Single(second["items"]!.AsArray())!;
        Assert.Equal("SpotOccupied", older["actionType"]!.GetValue<string>());
        Assert.Equal("OccupancyEvent", older["detailKind"]!.GetValue<string>());
        Assert.Null(older["reason"]);
        Assert.Null(second["nextCursor"]);
    }

    /// <summary>
    /// Подробности записи — <c>200</c>: запись как в поиске, затронутый сотрудник — прежний владелец места, запись не
    /// обезличена, ссылок на бронь и отметку у действия администратора нет.
    /// </summary>
    [Fact]
    public async Task DetailsShowRecordWithAffectedEmployee()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        var (historyId, owner) = await ReleaseOccupiedSpotAsync(client, admin);

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, $"/api/v1/admin/history/{historyId}", admin);

        var details = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(historyId.ToString(), details["item"]!["id"]!.GetValue<string>());
        Assert.Equal("AdminCorrection", details["item"]!["actionType"]!.GetValue<string>());
        Assert.Equal(Reason, details["item"]!["reason"]!.GetValue<string>());
        Assert.Equal(owner.UserId().ToString(), details["affectedUser"]!["id"]!.GetValue<string>());
        Assert.Equal("EMP001", details["affectedUser"]!["employeeId"]!.GetValue<string>());
        Assert.False(details["anonymized"]!.GetValue<bool>());
        Assert.Null(details["bookingId"]);
        Assert.Null(details["refusalReasonCode"]);
    }

    /// <summary>
    /// Разжалованный администратор: в живом access-токене роль Admin, а в БД — сотрудник. Политика пропускает запрос,
    /// координация отвечает <c>403 forbidden</c> без записей истории и отчётов.
    /// </summary>
    [Theory]
    [InlineData("POST", "/api/v1/admin/history/search")]
    [InlineData("GET", "/api/v1/admin/history/{historyId}")]
    [InlineData("GET", "/api/v1/admin/analytics/occupancy?from=2026-12-14T00:00:00Z&to=2026-12-14T06:00:00Z")]
    [InlineData("GET", "/api/v1/admin/analytics/requests?from=2026-12-14T00:00:00Z&to=2026-12-14T06:00:00Z")]
    public async Task DemotedAdministratorWithLiveTokenGetsNoData(string method, string path)
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        var (historyId, _) = await ReleaseOccupiedSpotAsync(client, admin);
        var demoted = await client.RegisterAsync("EMP002", "Бывший", "Админ");
        var staleToken = App.Services.GetRequiredService<IAccessTokenIssuer>().Issue(demoted.UserId(), UserRole.Admin).Value;

        using var response = await client.SendWithTokenAsync(
            new HttpMethod(method), path.Replace("{historyId}", historyId.ToString()), staleToken, method == "POST" ? new { } : null);

        var text = await response.Content.ReadAsStringAsync();
        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Forbidden, "forbidden");
        Assert.DoesNotContain(Reason, text);
        Assert.DoesNotContain("items", text);
    }

    /// <summary>Неизвестная запись истории — <c>404 history_not_found</c>.</summary>
    [Fact]
    public async Task UnknownRecordIsNotFound()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, $"/api/v1/admin/history/{Guid.NewGuid()}", admin);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.NotFound, "history_not_found");
    }

    /// <summary>Размер страницы меньше 1 — <c>400 validation_failed</c>.</summary>
    [Fact]
    public async Task NonPositiveLimitIsValidationFailed()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, SearchPath, admin, new { limit = 0 });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
    }

    /// <summary>
    /// Сотрудник занимает место, через минуту администратор освобождает его без вопроса. Возвращает ID записи истории
    /// из ответа действия и ответ регистрации владельца.
    /// </summary>
    private async Task<(Guid HistoryId, JsonNode Owner)> ReleaseOccupiedSpotAsync(HttpClient client, string adminToken)
    {
        var owner = await client.RegisterAsync("EMP001");
        await client.OccupyAsync(App, owner.AccessToken(), _spot.Id);
        App.Time.Advance(TimeSpan.FromMinutes(1));
        using var release = await client.SendAdminSpotActionAsync(
            adminToken, _spot.Id, "release", new { reason = Reason, doNotAskOwner = true });
        var result = await release.ReadJsonAsync(HttpStatusCode.OK);
        return (Guid.Parse(result["historyId"]!.GetValue<string>()), owner);
    }

    private static async Task<JsonNode> SearchAsync(HttpClient client, string token, object body)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Post, SearchPath, token, body);
        return await response.ReadJsonAsync(HttpStatusCode.OK);
    }
}
