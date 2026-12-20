using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// Место скрытого закрепления в ответе брони (ADR 0003): приложение хранит <c>heldSpot</c>, чтобы «Я приехал» работал
/// без связи, и перечитывает текущую бронь, когда закрепление переезжает.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class HeldSpotTests(PostgresDatabase database) : IAsyncLifetime
{
    private readonly ParkingSpot _first = new("1-1");
    private readonly ParkingSpot _second = new("1-2");

    private InputTestApplication? _app;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <summary>Парковка с одним этажом и двумя обычными местами.</summary>
    public async Task InitializeAsync() => _app = await InputTestApplication.StartAsync(
        database,
        floors: [("1", [_first, _second])]);

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Другой сотрудник занял место закрепления через «Занял»: текущая бронь показывает уже другое место, и именно его
    /// карта показывает как <c>Booked</c>.
    /// </summary>
    [Fact]
    public async Task CurrentShowsNewSpotAfterHoldMoved()
    {
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var otherToken = (await client.RegisterAsync("EMP002")).AccessToken();
        var heldSpotId = HeldSpotId(await CreateBookingAsync(client, ownerToken));
        var otherSpotId = heldSpotId == _first.Id ? _second.Id : _first.Id;

        await client.OccupyAsync(App, otherToken, heldSpotId);

        var current = await CurrentAsync(client, ownerToken);
        Assert.Equal(otherSpotId, HeldSpotId(current));
        Assert.Equal(otherSpotId == _first.Id ? "1-1" : "1-2", current["heldSpot"]!["number"]!.GetValue<string>());
    }

    /// <summary>
    /// Одно место занято, второе держит чужая бронь, поэтому новая бронь в виртуальной очереди без места; сотрудник
    /// освобождает занятое место — бронь получает закрепление, и текущая бронь показывает это место.
    /// </summary>
    [Fact]
    public async Task CurrentShowsSpotWhenQueuedBookingGetsHold()
    {
        using var client = App.CreateClient();
        var occupantToken = (await client.RegisterAsync("EMP008")).AccessToken();
        await client.OccupyAsync(App, occupantToken, _first.Id);
        var otherToken = (await client.RegisterAsync("EMP002")).AccessToken();
        Assert.Equal(_second.Id, HeldSpotId(await CreateBookingAsync(client, otherToken)));
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var queued = await CreateBookingAsync(client, ownerToken);
        Assert.True(queued["isVirtual"]!.GetValue<bool>());
        Assert.Null(queued["heldSpot"]);

        using (var released = await client.SendSpotActionAsync(occupantToken, _first.Id, "release", App.ManualAction()))
            await released.ReadJsonAsync(HttpStatusCode.OK);

        var current = await CurrentAsync(client, ownerToken);
        Assert.False(current["isVirtual"]!.GetValue<bool>());
        Assert.Equal(_first.Id, HeldSpotId(current));
    }

    /// <summary>
    /// «Я приехал» без связи: приложение отправляет офлайн-«Занял» на место закрепления. Действие принято, место занято
    /// владельцем, его бронь отменена — текущей брони нет.
    /// </summary>
    [Fact]
    public async Task OfflineOccupyOnHeldSpotOccupiesItAndCancelsBooking()
    {
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var heldSpotId = HeldSpotId(await CreateBookingAsync(client, ownerToken));

        using var response = await client.SubmitOfflineAsync(ownerToken, App.OfflineEvent(1, "Occupy", heldSpotId));

        var result = Assert.Single((await response.ReadJsonAsync(HttpStatusCode.OK))["results"]!.AsArray());
        Assert.Equal("Accepted", result!["result"]!.GetValue<string>());
        using var current = await client.SendWithTokenAsync(HttpMethod.Get, BookingTests.CurrentPath, ownerToken);
        Assert.Equal(HttpStatusCode.NoContent, current.StatusCode);
        using var occupyTaken = await client.SendSpotActionAsync(
            (await client.RegisterAsync("EMP002")).AccessToken(), heldSpotId, "occupy", App.ManualAction());
        await ApiProblemAssert.ReadAsync(occupyTaken, HttpStatusCode.Conflict, "spot_not_free");
    }

    private static async Task<JsonNode> CreateBookingAsync(HttpClient client, string accessToken)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Post, BookingTests.BookingsPath, accessToken);
        return await response.ReadJsonAsync(HttpStatusCode.Created);
    }

    private static async Task<JsonNode> CurrentAsync(HttpClient client, string accessToken)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, BookingTests.CurrentPath, accessToken);
        return await response.ReadJsonAsync(HttpStatusCode.OK);
    }

    private static Guid HeldSpotId(JsonNode booking) => Guid.Parse(booking["heldSpot"]!["spotId"]!.GetValue<string>());
}
