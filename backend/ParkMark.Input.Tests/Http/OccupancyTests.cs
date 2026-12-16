using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Coordination;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// «Занял», «Освободить», ответ на ночной вопрос и на вопрос администратора через HTTP на настоящей координации и
/// PostgreSQL.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class OccupancyTests(PostgresDatabase database) : IAsyncLifetime
{
    /// <summary>Полночь парковки (Москва), которой заканчивается первый день теста: 15.12.2026 00:00 МСК.</summary>
    private static readonly DateTimeOffset FirstMidnight = new(2026, 12, 14, 21, 0, 0, TimeSpan.Zero);

    private InputTestApplication? _app;
    private ParkingSpot _spot = null!;
    private Guid _floorId;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _app = await InputTestApplication.StartAsync(database);
        _spot = new ParkingSpot("1-1");
        _floorId = await _app.AddFloorAsync("1", _spot);
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// «Занял» — <c>200</c>: результат строкой, место с номером, этажом и статусом после отметки, время сервера.
    /// </summary>
    [Fact]
    public async Task OccupyReturnsResultWithSpotAndServerTime()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        App.Time.Advance(TimeSpan.FromMinutes(3));

        using var response = await SendAsync(client, token, "occupy", Manual(Guid.NewGuid()));

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("Accepted", result["result"]!.GetValue<string>());
        AssertSpot(result["spot"]!, "Occupied");
        Assert.Equal(App.Time.GetUtcNow(), Time(result["serverTime"]!));
        Assert.Equal(["result", "spot", "serverTime"], result.AsObject().Select(property => property.Key));
    }

    /// <summary>
    /// Повтор «Занял» с тем же <c>clientEventId</c> — <c>200</c> с первым результатом и ничего не применяет: место,
    /// освобождённое после первой отметки, остаётся свободным.
    /// </summary>
    [Fact]
    public async Task RepeatedOccupyReturnsFirstResultAndAppliesNothing()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        var clientEventId = Guid.NewGuid();
        using (var first = await SendAsync(client, token, "occupy", Manual(clientEventId)))
            await first.ReadJsonAsync(HttpStatusCode.OK);
        using (var release = await SendAsync(client, token, "release", Manual(Guid.NewGuid())))
            await release.ReadJsonAsync(HttpStatusCode.OK);

        using var repeated = await SendAsync(client, token, "occupy", Manual(clientEventId));

        var result = await repeated.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("Accepted", result["result"]!.GetValue<string>());
        AssertSpot(result["spot"]!, "Free");
        using var map = await client.SendWithTokenAsync(HttpMethod.Get, "/api/v1/parking/map", token);
        var spot = (await map.ReadJsonAsync(HttpStatusCode.OK))["floors"]![0]!["spots"]![0]!;
        Assert.Equal("Free", spot["status"]!.GetValue<string>());
        Assert.False(spot["isMine"]!.GetValue<bool>());
    }

    /// <summary>«Занял» на занятом другим месте — <c>409 spot_not_free</c> с <c>traceId</c>.</summary>
    [Fact]
    public async Task OccupyingTakenSpotIsRefused()
    {
        using var client = App.CreateClient();
        var owner = (await client.RegisterAsync("EMP001")).AccessToken();
        var late = (await client.RegisterAsync("EMP002")).AccessToken();
        using (var first = await SendAsync(client, owner, "occupy", Manual(Guid.NewGuid())))
            await first.ReadJsonAsync(HttpStatusCode.OK);

        using var response = await SendAsync(client, late, "occupy", Manual(Guid.NewGuid()));

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "spot_not_free");
    }

    /// <summary>«Занял» на несуществующем месте — <c>404 spot_not_found</c>.</summary>
    [Fact]
    public async Task OccupyingMissingSpotIsNotFound()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Post, $"/api/v1/spots/{Guid.NewGuid()}/occupy", token, Manual(Guid.NewGuid()));

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.NotFound, "spot_not_found");
    }

    /// <summary>«Освободить» своё место — <c>200</c>, место свободно; чужое место — <c>409 not_your_spot</c>.</summary>
    [Fact]
    public async Task ReleaseFreesOwnSpotAndRefusesOthers()
    {
        using var client = App.CreateClient();
        var owner = (await client.RegisterAsync("EMP001")).AccessToken();
        var stranger = (await client.RegisterAsync("EMP002")).AccessToken();
        using (var occupy = await SendAsync(client, owner, "occupy", Manual(Guid.NewGuid())))
            await occupy.ReadJsonAsync(HttpStatusCode.OK);

        using var foreign = await SendAsync(client, stranger, "release", Manual(Guid.NewGuid()));
        using var own = await SendAsync(client, owner, "release", Manual(Guid.NewGuid()));

        await ApiProblemAssert.ReadAsync(foreign, HttpStatusCode.Conflict, "not_your_spot");
        var result = await own.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("Accepted", result["result"]!.GetValue<string>());
        AssertSpot(result["spot"]!, "Free");
        Assert.Equal(App.Time.GetUtcNow(), Time(result["serverTime"]!));
    }

    /// <summary>
    /// Ответ «да» на ночной вопрос утром (вход заново: ночной access-токен истёк) — <c>200</c>: место снова занято
    /// владельцем, отметки «под вопросом» нет.
    /// </summary>
    [Fact]
    public async Task NightCheckAnswerKeepsSpot()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        using (var occupy = await SendAsync(client, token, "occupy", Manual(Guid.NewGuid())))
            await occupy.ReadJsonAsync(HttpStatusCode.OK);
        await QuestionAtFirstMidnightAsync();
        App.Time.SetUtcNow(FirstMidnight.AddHours(9));
        var morningToken = (await client.LoginAsync("EMP001")).AccessToken();

        using var response = await SendAsync(client, morningToken, "night-check", new { keepSpot = true });

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("Accepted", result["result"]!.GetValue<string>());
        AssertSpot(result["spot"]!, "Occupied");
        Assert.Equal(FirstMidnight.AddHours(9), Time(result["serverTime"]!));
    }

    /// <summary>Ответ на ночной вопрос, когда вопроса нет, — <c>409 night_check_not_pending</c>.</summary>
    [Fact]
    public async Task NightCheckWithoutQuestionIsRefused()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        using (var occupy = await SendAsync(client, token, "occupy", Manual(Guid.NewGuid())))
            await occupy.ReadJsonAsync(HttpStatusCode.OK);

        using var response = await SendAsync(client, token, "night-check", new { keepSpot = true });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "night_check_not_pending");
    }

    /// <summary>Ответ «уберу» на вопрос администратора — <c>200</c>: место сразу свободно.</summary>
    [Fact]
    public async Task MoveAnswerWillMoveFreesSpot()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        var adminId = (await client.RegisterAsync("ADM001")).UserId();
        using (var occupy = await SendAsync(client, token, "occupy", Manual(Guid.NewGuid())))
            await occupy.ReadJsonAsync(HttpStatusCode.OK);
        var question = await App.CallAsync<IAdminSpotCoordinator, ScenarioResult<AdminSpotActionView>>(admin =>
            admin.ReleaseSpotAsync(adminId, _spot.Id, "Уборка снега", doNotAskOwner: false, CancellationToken.None));
        Assert.True(question.Data!.OwnerNotified);

        using var response = await SendAsync(client, token, "move-answer", new { willMove = true });

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("Accepted", result["result"]!.GetValue<string>());
        AssertSpot(result["spot"]!, "Free");
    }

    /// <summary>Ответ на вопрос администратора, когда вопроса нет, — <c>409 move_question_not_pending</c>.</summary>
    [Fact]
    public async Task MoveAnswerWithoutQuestionIsRefused()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        using (var occupy = await SendAsync(client, token, "occupy", Manual(Guid.NewGuid())))
            await occupy.ReadJsonAsync(HttpStatusCode.OK);

        using var response = await SendAsync(client, token, "move-answer", new { willMove = false });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "move_question_not_pending");
    }

    /// <summary>Действие над местом без access-токена — <c>401 unauthenticated</c>, координация не вызывается.</summary>
    [Fact]
    public async Task OccupyWithoutTokenIsUnauthenticated()
    {
        using var client = App.CreateClient();

        using var response = await client.PostAsync(
            $"/api/v1/spots/{_spot.Id}/occupy", System.Net.Http.Json.JsonContent.Create(Manual(Guid.NewGuid())));

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    private Task<HttpResponseMessage> SendAsync(HttpClient client, string token, string action, object body) =>
        client.SendWithTokenAsync(HttpMethod.Post, $"/api/v1/spots/{_spot.Id}/{action}", token, body);

    private object Manual(Guid clientEventId) => new
    {
        clientEventId,
        deviceCreatedAt = App.Time.GetUtcNow().AddSeconds(-5)
    };

    /// <summary>Ночной вопрос в первую полночь: первый проход заводит задание полуночи, второй его выполняет.</summary>
    private async Task QuestionAtFirstMidnightAsync()
    {
        await ProcessDueMidnightsAsync();
        App.Time.SetUtcNow(FirstMidnight);
        await ProcessDueMidnightsAsync();
    }

    private Task<DueRunReport> ProcessDueMidnightsAsync() =>
        App.CallAsync<IParkingDayCoordinator, DueRunReport>(
            parkingDay => parkingDay.ProcessDueMidnightsAsync(CancellationToken.None));

    private void AssertSpot(JsonNode spot, string status)
    {
        Assert.Equal(_spot.Id.ToString(), spot["spotId"]!.GetValue<string>());
        Assert.Equal("1-1", spot["number"]!.GetValue<string>());
        Assert.Equal(_floorId.ToString(), spot["floorId"]!.GetValue<string>());
        Assert.Equal("1", spot["floorNumber"]!.GetValue<string>());
        Assert.Equal(status, spot["status"]!.GetValue<string>());
    }

    private static DateTimeOffset Time(JsonNode value) =>
        DateTimeOffset.Parse(value.GetValue<string>(), CultureInfo.InvariantCulture);
}
