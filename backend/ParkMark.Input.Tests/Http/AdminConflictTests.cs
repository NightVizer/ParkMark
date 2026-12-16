using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Офлайн-конфликты глазами администратора через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class AdminConflictTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string ConflictsPath = "/api/v1/admin/conflicts";
    private const string Reason = "Разобрались на месте";

    private InputTestApplication? _app;
    private ParkingSpot _spot = null!;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _app = await InputTestApplication.StartAsync(database);
        _spot = new ParkingSpot("1-1");
        await _app.AddFloorAsync("1", _spot);
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Открытый конфликт виден в фильтре <c>open</c>: ID записи истории, время, действие <c>Occupy</c>, место в
    /// текущем состоянии, автор, не разрешён, решения нет. В фильтре <c>resolved</c> его нет.
    /// </summary>
    [Fact]
    public async Task OpenConflictIsListedWithAuthorSpotAndAction()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        var (_, authorId) = await client.OpenConflictAsync(App, _spot.Id);

        var open = await ListAsync(client, admin, "open");
        var resolved = await ListAsync(client, admin, "resolved");

        var conflict = Assert.Single(open["items"]!.AsArray())!;
        Assert.NotEqual(Guid.Empty, Guid.Parse(conflict["historyId"]!.GetValue<string>()));
        Assert.Equal(App.Time.GetUtcNow(), conflict["createdAt"]!.GetTime());
        Assert.Equal("Occupy", conflict["action"]!.GetValue<string>());
        Assert.Equal(_spot.Id.ToString(), conflict["spot"]!["spotId"]!.GetValue<string>());
        Assert.Equal("Occupied", conflict["spot"]!["status"]!.GetValue<string>());
        Assert.Equal(authorId.ToString(), conflict["user"]!["id"]!.GetValue<string>());
        Assert.Equal("EMP002", conflict["user"]!["employeeId"]!.GetValue<string>());
        Assert.False(conflict["resolved"]!.GetValue<bool>());
        Assert.Null(conflict["resolution"]);
        Assert.Empty(resolved["items"]!.AsArray());
    }

    /// <summary>
    /// Разрешение без исправления — <c>200</c>: конфликт разрешён администратором, место не изменилось; конфликт
    /// переходит в фильтр <c>resolved</c>. Повтор — <c>409 conflict_already_resolved</c>.
    /// </summary>
    [Fact]
    public async Task ResolvingClosesConflictAndRepeatIsRefused()
    {
        using var client = App.CreateClient();
        var admin = await client.RegisterAsync("ADM001");
        await client.OpenConflictAsync(App, _spot.Id);
        var historyId = await SingleOpenConflictAsync(client, admin.AccessToken());

        using var response = await ResolveAsync(client, admin.AccessToken(), historyId, new { reason = Reason });
        using var repeated = await ResolveAsync(client, admin.AccessToken(), historyId, new { reason = Reason });

        var conflict = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(historyId.ToString(), conflict["historyId"]!.GetValue<string>());
        Assert.True(conflict["resolved"]!.GetValue<bool>());
        Assert.Equal("Occupied", conflict["spot"]!["status"]!.GetValue<string>());
        var resolution = conflict["resolution"]!;
        Assert.NotEqual(Guid.Empty, Guid.Parse(resolution["historyId"]!.GetValue<string>()));
        Assert.Equal(App.Time.GetUtcNow(), resolution["resolvedAt"]!.GetTime());
        Assert.Equal(admin.UserId().ToString(), resolution["resolvedBy"]!["id"]!.GetValue<string>());
        await ApiProblemAssert.ReadAsync(repeated, HttpStatusCode.Conflict, "conflict_already_resolved");
        var resolved = await ListAsync(client, admin.AccessToken(), "resolved");
        Assert.Equal(historyId.ToString(), Assert.Single(resolved["items"]!.AsArray())!["historyId"]!.GetValue<string>());
        Assert.Empty((await ListAsync(client, admin.AccessToken(), "open"))["items"]!.AsArray());
    }

    /// <summary>
    /// Разрешение с исправлением места: «Занял» закрытого места стал конфликтом, администратор разрешает его,
    /// открывая место (<c>correction = Reopen</c>), — место в ответе свободно.
    /// </summary>
    [Fact]
    public async Task ResolvingWithCorrectionChangesSpot()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        var author = (await client.RegisterAsync("EMP001")).AccessToken();
        using (var close = await client.SendAdminSpotActionAsync(admin, _spot.Id, "close", new { reason = "Ремонт" }))
            await close.ReadJsonAsync(HttpStatusCode.OK);
        using (var offline = await client.SubmitOfflineAsync(author, App.OfflineEvent(1, "Occupy", _spot.Id)))
        {
            var outcome = (await offline.ReadJsonAsync(HttpStatusCode.OK))["results"]![0]!;
            Assert.Equal(("Conflict", "spot_unavailable"),
                (outcome["result"]!.GetValue<string>(), outcome["reasonCode"]!.GetValue<string>()));
        }

        var historyId = await SingleOpenConflictAsync(client, admin);
        using var response = await ResolveAsync(client, admin, historyId, new { reason = Reason, correction = "Reopen" });

        var conflict = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.True(conflict["resolved"]!.GetValue<bool>());
        Assert.Equal("Free", conflict["spot"]!["status"]!.GetValue<string>());
    }

    /// <summary>
    /// Конфликт разрешается сам: занявший освобождает место, и офлайн-«Занял» автора применяется — место занято
    /// автором, конфликт в фильтре <c>resolved</c> с решением без администратора (<c>resolvedBy = null</c>).
    /// </summary>
    [Fact]
    public async Task ConflictIsResolvedAutomaticallyWhenSpotIsReleased()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        var (occupant, authorId) = await client.OpenConflictAsync(App, _spot.Id);

        using (var release = await client.SendSpotActionAsync(occupant, _spot.Id, "release", App.ManualAction()))
            await release.ReadJsonAsync(HttpStatusCode.OK);

        var conflict = Assert.Single((await ListAsync(client, admin, "resolved"))["items"]!.AsArray())!;
        Assert.True(conflict["resolved"]!.GetValue<bool>());
        Assert.Equal("Occupied", conflict["spot"]!["status"]!.GetValue<string>());
        Assert.Equal(authorId.ToString(), conflict["user"]!["id"]!.GetValue<string>());
        Assert.Null(conflict["resolution"]!["resolvedBy"]);
        Assert.Empty((await ListAsync(client, admin, "open"))["items"]!.AsArray());
    }

    /// <summary>Неизвестный конфликт — <c>404 conflict_not_found</c>.</summary>
    [Fact]
    public async Task ResolvingUnknownConflictIsNotFound()
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var response = await ResolveAsync(client, admin, Guid.NewGuid(), new { reason = Reason });

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.NotFound, "conflict_not_found");
    }

    /// <summary>Без фильтра видны и открытые, и разрешённые; <c>limit</c> режет страницу и даёт курсор следующей.</summary>
    [Fact]
    public async Task ListWithoutFilterIsPaged()
    {
        var second = new ParkingSpot("1-2");
        await App.AddFloorAsync("2", second);
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        await client.OpenConflictAsync(App, _spot.Id);
        await client.OpenConflictAsync(App, second.Id, "EMP003", "EMP004");
        var resolvedId = await SingleOpenConflictAsync(client, admin, _spot.Id);
        using (var resolve = await ResolveAsync(client, admin, resolvedId, new { reason = Reason }))
            await resolve.ReadJsonAsync(HttpStatusCode.OK);

        using var firstResponse = await client.SendWithTokenAsync(HttpMethod.Get, $"{ConflictsPath}?limit=1", admin);
        var first = await firstResponse.ReadJsonAsync(HttpStatusCode.OK);
        var cursor = first["nextCursor"]!.GetValue<string>();
        using var nextResponse = await client.SendWithTokenAsync(
            HttpMethod.Get, $"{ConflictsPath}?limit=1&cursor={Uri.EscapeDataString(cursor)}", admin);
        var next = await nextResponse.ReadJsonAsync(HttpStatusCode.OK);

        var items = first["items"]!.AsArray().Concat(next["items"]!.AsArray()).ToArray();
        Assert.Equal(2, items.Length);
        Assert.Equal([false, true], items.Select(item => item!["resolved"]!.GetValue<bool>()).Order());
    }

    private static async Task<JsonNode> ListAsync(HttpClient client, string admin, string state)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, $"{ConflictsPath}?state={state}", admin);
        return await response.ReadJsonAsync(HttpStatusCode.OK);
    }

    /// <summary>ID единственного открытого конфликта — всего или только указанного места.</summary>
    private static async Task<Guid> SingleOpenConflictAsync(HttpClient client, string admin, Guid? spotId = null)
    {
        var open = await ListAsync(client, admin, "open");
        var conflict = Assert.Single(open["items"]!.AsArray(),
            item => spotId is null || item!["spot"]!["spotId"]!.GetValue<string>() == spotId.ToString());
        return Guid.Parse(conflict!["historyId"]!.GetValue<string>());
    }

    private static Task<HttpResponseMessage> ResolveAsync(HttpClient client, string admin, Guid historyId, object body) =>
        client.SendWithTokenAsync(HttpMethod.Post, $"{ConflictsPath}/{historyId}/resolve", admin, body);
}
