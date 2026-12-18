using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// Действия администратора над местом через HTTP на настоящей координации и PostgreSQL: закрыть, открыть, освободить
/// с вопросом владельцу и без, назначить, «Освободить все».
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class AdminSpotTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string Reason = "Ремонт разметки";
    private const string ReleaseAllPath = "/api/v1/admin/parking/release-all";

    private InputTestApplication? _app;
    private ParkingSpot _spot = null!;
    private ParkingSpot _secondSpot = null!;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _app = await InputTestApplication.StartAsync(database);
        _spot = new ParkingSpot("1-1");
        _secondSpot = new ParkingSpot("1-2");
        await _app.AddFloorAsync("1", _spot, _secondSpot);
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Закрыть свободное место — <c>200</c>: место недоступно и выведено из работы, ID записи истории, владелец не
    /// уведомлён. Повторное закрытие ничего не меняет — <c>409 transition_not_allowed</c>.
    /// </summary>
    [Fact]
    public async Task CloseTakesSpotOutOfServiceAndRepeatIsRefused()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var response = await client.SendAdminSpotActionAsync(admin, _spot.Id, "close", new { reason = Reason });
        using var repeated = await client.SendAdminSpotActionAsync(admin, _spot.Id, "close", new { reason = Reason });

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(["spot", "historyId", "ownerNotified"], result.AsObject().Select(property => property.Key));
        AssertSpot(result["spot"]!, _spot, "Unavailable");
        Assert.False(result["spot"]!["isActive"]!.GetValue<bool>());
        Assert.NotEqual(Guid.Empty, Guid.Parse(result["historyId"]!.GetValue<string>()));
        Assert.False(result["ownerNotified"]!.GetValue<bool>());
        await ApiProblemAssert.ReadAsync(repeated, HttpStatusCode.Conflict, "transition_not_allowed");
    }

    /// <summary>
    /// Открыть закрытое место — <c>200</c>: место свободно и снова в работе. Открыть открытое — <c>409
    /// transition_not_allowed</c>.
    /// </summary>
    [Fact]
    public async Task ReopenReturnsClosedSpotToServiceAndRefusesOpenSpot()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        using (var close = await client.SendAdminSpotActionAsync(admin, _spot.Id, "close", new { reason = Reason }))
            await close.ReadJsonAsync(HttpStatusCode.OK);

        using var response = await client.SendAdminSpotActionAsync(admin, _spot.Id, "reopen", new { reason = "Разметка готова" });
        using var openSpot = await client.SendAdminSpotActionAsync(admin, _secondSpot.Id, "reopen", new { reason = "Разметка готова" });

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        AssertSpot(result["spot"]!, _spot, "Free");
        Assert.True(result["spot"]!["isActive"]!.GetValue<bool>());
        Assert.False(result["ownerNotified"]!.GetValue<bool>());
        await ApiProblemAssert.ReadAsync(openSpot, HttpStatusCode.Conflict, "transition_not_allowed");
    }

    /// <summary>
    /// Освободить с вопросом владельцу — <c>200</c>: владелец уведомлён, место остаётся занятым до ответа и
    /// администратор видит, кто его занимает. Повтор при открытом вопросе — <c>200</c> с прежней записью истории,
    /// второго вопроса нет.
    /// </summary>
    [Fact]
    public async Task ReleaseAsksOwnerAndKeepsSpotOccupied()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        var owner = await client.RegisterAsync("EMP001");
        await client.OccupyAsync(App, owner.AccessToken(), _spot.Id);

        using var response = await client.SendAdminSpotActionAsync(admin, _spot.Id, "release", new { reason = Reason, doNotAskOwner = false });
        using var repeated = await client.SendAdminSpotActionAsync(admin, _spot.Id, "release", new { reason = Reason, doNotAskOwner = false });

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        AssertSpot(result["spot"]!, _spot, "Occupied");
        Assert.Equal(owner.UserId().ToString(), result["spot"]!["occupant"]!["userId"]!.GetValue<string>());
        Assert.True(result["ownerNotified"]!.GetValue<bool>());
        var again = await repeated.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(result["historyId"]!.GetValue<string>(), again["historyId"]!.GetValue<string>());
        Assert.True(again["ownerNotified"]!.GetValue<bool>());
    }

    /// <summary>
    /// Освободить без вопроса (<c>doNotAskOwner = true</c>) — <c>200</c>: место сразу свободно, вопроса владельцу нет,
    /// но владелец получил «Место освобождено», поэтому <c>ownerNotified = true</c>. Освободить свободное место —
    /// <c>409 transition_not_allowed</c>.
    /// </summary>
    [Fact]
    public async Task ReleaseWithoutAskingFreesSpotAtOnce()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        var owner = (await client.RegisterAsync("EMP001")).AccessToken();
        await client.OccupyAsync(App, owner, _spot.Id);

        using var response = await client.SendAdminSpotActionAsync(admin, _spot.Id, "release", new { reason = Reason, doNotAskOwner = true });
        using var freeSpot = await client.SendAdminSpotActionAsync(admin, _secondSpot.Id, "release", new { reason = Reason, doNotAskOwner = true });

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        AssertSpot(result["spot"]!, _spot, "Free");
        Assert.Null(result["spot"]!["occupant"]);
        Assert.True(result["ownerNotified"]!.GetValue<bool>());
        await ApiProblemAssert.ReadAsync(freeSpot, HttpStatusCode.Conflict, "transition_not_allowed");
    }

    /// <summary>
    /// Назначить место сотруднику — <c>200</c>: место занято им. Без <c>targetUserId</c> администратор назначает место
    /// себе. Неизвестный получатель из тела — ошибка ввода <c>400 user_not_found</c>.
    /// </summary>
    [Fact]
    public async Task AssignGivesSpotToEmployeeOrToAdministratorHimself()
    {
        using var client = App.CreateClient();
        var admin = await client.RegisterAsync("ADM001");
        var employee = await client.RegisterAsync("EMP001");

        using var toEmployee = await client.SendAdminSpotActionAsync(admin.AccessToken(), _spot.Id, "assign", new { targetUserId = employee.UserId(), reason = Reason });
        using var toSelf = await client.SendAdminSpotActionAsync(admin.AccessToken(), _secondSpot.Id, "assign", new { reason = Reason });
        using var unknown = await client.SendAdminSpotActionAsync(admin.AccessToken(), _secondSpot.Id, "assign", new { targetUserId = Guid.NewGuid(), reason = Reason });

        var assigned = await toEmployee.ReadJsonAsync(HttpStatusCode.OK);
        AssertSpot(assigned["spot"]!, _spot, "Occupied");
        Assert.Equal(employee.UserId().ToString(), assigned["spot"]!["occupant"]!["userId"]!.GetValue<string>());
        Assert.Equal("EMP001", assigned["spot"]!["occupant"]!["employeeId"]!.GetValue<string>());
        Assert.False(assigned["ownerNotified"]!.GetValue<bool>());
        var self = await toSelf.ReadJsonAsync(HttpStatusCode.OK);
        AssertSpot(self["spot"]!, _secondSpot, "Occupied");
        Assert.True(self["spot"]!["isMine"]!.GetValue<bool>());
        Assert.Equal(admin.UserId().ToString(), self["spot"]!["occupant"]!["userId"]!.GetValue<string>());
        await ApiProblemAssert.ReadAsync(unknown, HttpStatusCode.BadRequest, "user_not_found");
    }

    /// <summary>
    /// «Освободить все» — <c>200</c> с числом освобождённых мест; на карте все места свободны. Без занятых мест —
    /// <c>0</c>.
    /// </summary>
    [Fact]
    public async Task ReleaseAllFreesEveryOccupiedSpotAndCountsThem()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        await client.OccupyAsync(App, (await client.RegisterAsync("EMP001")).AccessToken(), _spot.Id);
        await client.OccupyAsync(App, (await client.RegisterAsync("EMP002")).AccessToken(), _secondSpot.Id);

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Post, ReleaseAllPath, admin, new { reason = "Снегоуборка" });
        using var again = await client.SendWithTokenAsync(
            HttpMethod.Post, ReleaseAllPath, admin, new { reason = "Снегоуборка" });

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(["releasedCount"], result.AsObject().Select(property => property.Key));
        Assert.Equal(2, result["releasedCount"]!.GetValue<int>());
        Assert.Equal(0, (await again.ReadJsonAsync(HttpStatusCode.OK))["releasedCount"]!.GetValue<int>());
        using var map = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/parking/map", admin);
        var spots = (await map.ReadJsonAsync(HttpStatusCode.OK))["floors"]![0]!["spots"]!.AsArray();
        Assert.All(spots, spot => Assert.Equal("Free", spot!["status"]!.GetValue<string>()));
    }

    /// <summary>
    /// Пустая или пробельная причина у любого действия администратора — <c>400 validation_failed</c>, действие не
    /// выполняется: место остаётся открытым.
    /// </summary>
    [Theory]
    [InlineData("close", "")]
    [InlineData("close", "   ")]
    [InlineData("reopen", "")]
    [InlineData("release", "")]
    [InlineData("assign", "")]
    [InlineData("release-all", "")]
    public async Task EmptyReasonIsValidationFailed(string action, string reason)
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var response = action == "release-all"
            ? await client.SendWithTokenAsync(HttpMethod.Post, ReleaseAllPath, admin, new { reason })
            : await client.SendAdminSpotActionAsync(admin, _spot.Id, action, new { reason, doNotAskOwner = false });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        using var map = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/parking/map", admin);
        var spot = (await map.ReadJsonAsync(HttpStatusCode.OK))["floors"]![0]!["spots"]![0]!;
        Assert.True(spot["isActive"]!.GetValue<bool>());
    }

    /// <summary>Действие над неизвестным местом — <c>404 spot_not_found</c>.</summary>
    [Theory]
    [InlineData("close")]
    [InlineData("reopen")]
    [InlineData("release")]
    [InlineData("assign")]
    public async Task UnknownSpotIsNotFound(string action)
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var response = await client.SendAdminSpotActionAsync(admin, Guid.NewGuid(), action, new { reason = Reason, doNotAskOwner = false });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.NotFound, "spot_not_found");
    }

    private static void AssertSpot(JsonNode spot, ParkingSpot expected, string status)
    {
        Assert.Equal(expected.Id.ToString(), spot["id"]!.GetValue<string>());
        Assert.Equal(expected.Number, spot["number"]!.GetValue<string>());
        Assert.Equal(status, spot["status"]!.GetValue<string>());
    }
}
