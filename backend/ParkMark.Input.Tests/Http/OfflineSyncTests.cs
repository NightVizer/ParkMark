using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Пакет офлайн-действий через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class OfflineSyncTests(PostgresDatabase database) : IAsyncLifetime
{
    private InputTestApplication? _app;
    private ParkingSpot _free = null!;
    private ParkingSpot _occupied = null!;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        _app = await InputTestApplication.StartAsync(database);
        _free = new ParkingSpot("1-1");
        _occupied = new ParkingSpot("1-2");
        await _app.AddFloorAsync("1", _free, _occupied);
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Пакет из трёх действий — <c>200</c> с исходом каждого в порядке <c>sequence</c>: «Занял» свободного места
    /// принято и применено раньше второго, поэтому «Занял» чужого места — конфликт с <c>already_occupying</c>; действие о
    /// несуществующем месте отклонено с <c>spot_not_found</c>. Принятое действие видно следующим запросом: другой
    /// сотрудник онлайн это место уже не займёт.
    /// </summary>
    [Fact]
    public async Task EachEventGetsItsOutcomeInSequenceOrder()
    {
        using var client = App.CreateClient();
        var occupant = (await client.RegisterAsync("EMP001")).AccessToken();
        var author = (await client.RegisterAsync("EMP002")).AccessToken();
        var other = (await client.RegisterAsync("EMP003")).AccessToken();
        await client.OccupyAsync(App, occupant, _occupied.Id);
        var accepted = Guid.NewGuid();
        var conflict = Guid.NewGuid();
        var rejected = Guid.NewGuid();

        using var response = await client.SubmitOfflineAsync(
            author,
            App.OfflineEvent(3, "Occupy", Guid.NewGuid(), rejected),
            App.OfflineEvent(1, "Occupy", _free.Id, accepted),
            App.OfflineEvent(2, "Occupy", _occupied.Id, conflict));

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(["results", "serverTime"], result.AsObject().Select(property => property.Key));
        Assert.Equal(App.Time.GetUtcNow(), result["serverTime"]!.GetTime());
        var results = result["results"]!.AsArray();
        Assert.Equal(
            [(accepted, "Accepted", null), (conflict, "Conflict", "already_occupying"), (rejected, "Rejected", "spot_not_found")],
            results.Select(Outcome));
        using var occupyTaken = await client.SendSpotActionAsync(other, _free.Id, "occupy", App.ManualAction());
        await ApiProblemAssert.ReadAsync(occupyTaken, HttpStatusCode.Conflict, "spot_not_free");
    }

    /// <summary>Пустой пакет — не ошибка: <c>200</c> с пустым <c>results</c>.</summary>
    [Fact]
    public async Task EmptyBatchGivesEmptyResults()
    {
        using var client = App.CreateClient();
        var employee = (await client.RegisterAsync("EMP001")).AccessToken();

        using var response = await client.SubmitOfflineAsync(employee);

        var result = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Empty(result["results"]!.AsArray());
    }

    /// <summary>Повтор пакета с теми же <c>clientEventId</c> возвращает первые исходы.</summary>
    [Fact]
    public async Task RepeatedBatchReturnsFirstOutcomes()
    {
        using var client = App.CreateClient();
        var employee = (await client.RegisterAsync("EMP001")).AccessToken();
        var occupy = App.OfflineEvent(1, "Occupy", _free.Id);

        using (var first = await client.SubmitOfflineAsync(employee, occupy))
            await first.ReadJsonAsync(HttpStatusCode.OK);
        using var repeated = await client.SubmitOfflineAsync(employee, occupy);

        var result = await repeated.ReadJsonAsync(HttpStatusCode.OK);
        var outcome = Outcome(Assert.Single(result["results"]!.AsArray()));
        Assert.Equal(("Accepted", (string?)null), (outcome.Result, outcome.ReasonCode));
    }

    /// <summary>Без access-токена — <c>401 unauthenticated</c>.</summary>
    [Fact]
    public async Task AnonymousIsUnauthenticated()
    {
        using var client = App.CreateClient();

        using var response = await client.PostAsync("/api/v1/offline-sync", JsonContent(new { events = Array.Empty<object>() }));

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    private static (Guid ClientEventId, string Result, string? ReasonCode) Outcome(JsonNode? item) =>
        (Guid.Parse(item!["clientEventId"]!.GetValue<string>()),
            item["result"]!.GetValue<string>(),
            item["reasonCode"]?.GetValue<string>());

    private static System.Net.Http.Json.JsonContent JsonContent(object body) => System.Net.Http.Json.JsonContent.Create(body);
}
