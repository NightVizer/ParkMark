using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>
/// Скрытое закрепление на карте (ADR 0003): все видят место как <c>Booked</c>, чья бронь — только администратор;
/// карта получает сигнал, когда закрепление появляется, снимается или переезжает.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class BookedSpotMapTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string MapPath = "/api/v1/parking/map";
    private const string Reason = "Проверка брони";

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
    /// Бронь закрепила место: другой сотрудник и сам владелец видят его как <c>Booked</c> без сведений о брони, место
    /// по-прежнему подходит и не «моё»; администратор видит бронь, её владельца и сроки. Карта получила сигнал о месте.
    /// </summary>
    [Fact]
    public async Task BookedSpotIsVisibleToAllButOnlyAdministratorSeesWhoseBooking()
    {
        using var client = App.CreateClient();
        var owner = await client.RegisterAsync("EMP001", "Бронев", "Иван", "Сергеевич");
        var otherToken = (await client.RegisterAsync("EMP002")).AccessToken();
        var adminToken = (await client.RegisterAsync("ADM001")).AccessToken();
        var bookingId = await CreateBookingAsync(client, owner.AccessToken());

        var booked = Assert.Single(await SpotsAsync(client, otherToken), spot => Status(spot) == "Booked");
        var heldSpotId = Id(booked);
        Assert.Null(booked["heldBooking"]);
        Assert.Null(booked["occupant"]);
        Assert.True(booked["availableForMe"]!.GetValue<bool>());
        Assert.False(booked["isMine"]!.GetValue<bool>());
        using (var otherResponse = await client.SendWithTokenAsync(HttpMethod.Get, MapPath, otherToken))
        {
            var otherText = await otherResponse.Content.ReadAsStringAsync();
            Assert.DoesNotContain("EMP001", otherText);
            Assert.DoesNotContain(bookingId.ToString(), otherText);
        }

        var ownSpot = Assert.Single(await SpotsAsync(client, owner.AccessToken()), spot => Status(spot) == "Booked");
        Assert.Equal(heldSpotId, Id(ownSpot));
        Assert.Null(ownSpot["heldBooking"]);
        Assert.False(ownSpot["isMine"]!.GetValue<bool>());

        var adminSpot = Assert.Single(await SpotsAsync(client, adminToken), spot => Status(spot) == "Booked");
        Assert.Equal(heldSpotId, Id(adminSpot));
        var held = adminSpot["heldBooking"]!.AsObject();
        Assert.Equal(
            ["bookingId", "userId", "employeeId", "fullName", "createdAt", "deadlineAt"],
            held.Select(property => property.Key));
        Assert.Equal(bookingId.ToString(), held["bookingId"]!.GetValue<string>());
        Assert.Equal(owner.UserId().ToString(), held["userId"]!.GetValue<string>());
        Assert.Equal("EMP001", held["employeeId"]!.GetValue<string>());
        Assert.Equal("Бронев Иван Сергеевич", held["fullName"]!.GetValue<string>());
        Assert.Equal(InputTestApplication.StartTime, held["createdAt"]!.GetTime());
        Assert.Equal(InputTestApplication.StartTime.AddHours(1), held["deadlineAt"]!.GetTime());

        Assert.Contains(App.MapUpdates.Updates, update => update.SpotIds.Contains(heldSpotId));
    }

    /// <summary>
    /// Администратор отменяет бронь по <c>bookingId</c> с карты: место снова <c>Free</c> без сведений о брони, карта
    /// получила сигнал о нём.
    /// </summary>
    [Fact]
    public async Task AdminCancelFromMapFreesBookedSpot()
    {
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var adminToken = (await client.RegisterAsync("ADM001")).AccessToken();
        await CreateBookingAsync(client, ownerToken);
        var booked = Assert.Single(await SpotsAsync(client, adminToken), spot => Status(spot) == "Booked");
        var bookingId = booked["heldBooking"]!["bookingId"]!.GetValue<string>();
        var signals = App.MapUpdates.Updates.Count;

        using var cancelled = await client.SendWithTokenAsync(
            HttpMethod.Delete, $"/api/v1/admin/bookings/{bookingId}", adminToken);

        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        var spot = SpotOf(await SpotsAsync(client, adminToken), Id(booked));
        Assert.Equal("Free", Status(spot));
        Assert.Null(spot["heldBooking"]);
        Assert.Contains(App.MapUpdates.Updates.Skip(signals), update => update.SpotIds.Contains(Id(booked)));
    }

    /// <summary>Сотрудник отменил свою бронь: место снова <c>Free</c>, карта получила сигнал о нём.</summary>
    [Fact]
    public async Task OwnerCancelFreesBookedSpot()
    {
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var bookingId = await CreateBookingAsync(client, ownerToken);
        var heldSpotId = Id(Assert.Single(await SpotsAsync(client, ownerToken), spot => Status(spot) == "Booked"));
        var signals = App.MapUpdates.Updates.Count;

        using var cancelled = await client.SendWithTokenAsync(
            HttpMethod.Delete, $"{BookingTests.BookingsPath}/{bookingId}", ownerToken);

        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.All(await SpotsAsync(client, ownerToken), spot => Assert.Equal("Free", Status(spot)));
        Assert.Contains(App.MapUpdates.Updates.Skip(signals), update => update.SpotIds.Contains(heldSpotId));
    }

    /// <summary>
    /// Бронь ждёт ответа на предложение продления — место всё ещё <c>Booked</c>; бронь истекла без ответа: место снова
    /// <c>Free</c>, карта получила сигнал о нём.
    /// </summary>
    [Fact]
    public async Task ExpiredBookingFreesBookedSpot()
    {
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        await CreateBookingAsync(client, ownerToken);
        var heldSpotId = Id(Assert.Single(await SpotsAsync(client, ownerToken), spot => Status(spot) == "Booked"));
        App.Time.SetUtcNow(InputTestApplication.StartTime.AddHours(1));
        await App.ProcessDueDeadlinesAsync();
        var offeredToken = (await client.LoginAsync("EMP001")).AccessToken();
        Assert.Equal("Booked", Status(SpotOf(await SpotsAsync(client, offeredToken), heldSpotId)));
        var signals = App.MapUpdates.Updates.Count;

        App.Time.SetUtcNow(InputTestApplication.StartTime.AddHours(1).AddMinutes(10));
        await App.ProcessDueDeadlinesAsync();

        var token = (await client.LoginAsync("EMP001")).AccessToken();
        Assert.All(await SpotsAsync(client, token), spot => Assert.Equal("Free", Status(spot)));
        Assert.Contains(App.MapUpdates.Updates.Skip(signals), update => update.SpotIds.Contains(heldSpotId));
    }

    /// <summary>
    /// «Я приехал»: забронированное место становится занятым владельцем, <c>Booked</c> на карте нет, карта получила
    /// сигнал о месте.
    /// </summary>
    [Fact]
    public async Task ArrivalTurnsBookedSpotOccupied()
    {
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var bookingId = await CreateBookingAsync(client, ownerToken);
        var heldSpotId = Id(Assert.Single(await SpotsAsync(client, ownerToken), spot => Status(spot) == "Booked"));
        var signals = App.MapUpdates.Updates.Count;

        using var arrived = await client.SendWithTokenAsync(
            HttpMethod.Post, $"{BookingTests.BookingsPath}/{bookingId}/arrive", ownerToken);

        await arrived.ReadJsonAsync(HttpStatusCode.OK);
        var spots = await SpotsAsync(client, ownerToken);
        Assert.DoesNotContain(spots, spot => Status(spot) == "Booked");
        var mine = SpotOf(spots, heldSpotId);
        Assert.Equal("Occupied", Status(mine));
        Assert.True(mine["isMine"]!.GetValue<bool>());
        Assert.Contains(App.MapUpdates.Updates.Skip(signals), update => update.SpotIds.Contains(heldSpotId));
    }

    /// <summary>
    /// «Занял» на забронированном месте разрешён: место занято, а закрепление переехало на другое свободное место.
    /// Карта получила один сигнал об обоих местах.
    /// </summary>
    [Fact]
    public async Task OccupyOnBookedSpotMovesBookingToAnotherSpot()
    {
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var otherToken = (await client.RegisterAsync("EMP002")).AccessToken();
        await CreateBookingAsync(client, ownerToken);
        var heldSpotId = Id(Assert.Single(await SpotsAsync(client, otherToken), spot => Status(spot) == "Booked"));
        var freeSpotId = heldSpotId == _first.Id ? _second.Id : _first.Id;
        var signals = App.MapUpdates.Updates.Count;

        await client.OccupyAsync(App, otherToken, heldSpotId);

        var spots = await SpotsAsync(client, otherToken);
        Assert.Equal("Occupied", Status(SpotOf(spots, heldSpotId)));
        Assert.Equal("Booked", Status(SpotOf(spots, freeSpotId)));
        var update = Assert.Single(App.MapUpdates.Updates.Skip(signals));
        Assert.Contains(heldSpotId, update.SpotIds);
        Assert.Contains(freeSpotId, update.SpotIds);
    }

    /// <summary>
    /// Администратор закрывает забронированное место: место закрыто, закрепление переехало на другое свободное место,
    /// карта получила сигнал об обоих местах.
    /// </summary>
    [Fact]
    public async Task AdminCloseOnBookedSpotMovesBookingToAnotherSpot()
    {
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var adminToken = (await client.RegisterAsync("ADM001")).AccessToken();
        await CreateBookingAsync(client, ownerToken);
        var heldSpotId = Id(Assert.Single(await SpotsAsync(client, adminToken), spot => Status(spot) == "Booked"));
        var freeSpotId = heldSpotId == _first.Id ? _second.Id : _first.Id;
        var signals = App.MapUpdates.Updates.Count;

        using var closed = await client.SendAdminSpotActionAsync(adminToken, heldSpotId, "close", new { reason = Reason });

        var result = await closed.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("Unavailable", result["spot"]!["status"]!.GetValue<string>());
        Assert.Equal("Booked", Status(SpotOf(await SpotsAsync(client, adminToken), freeSpotId)));
        var update = Assert.Single(App.MapUpdates.Updates.Skip(signals));
        Assert.Contains(heldSpotId, update.SpotIds);
        Assert.Contains(freeSpotId, update.SpotIds);
    }

    /// <summary>
    /// Администратор назначает забронированное место другому сотруднику: место занято им, закрепление переехало на
    /// другое свободное место.
    /// </summary>
    [Fact]
    public async Task AdminAssignOnBookedSpotMovesBookingToAnotherSpot()
    {
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var assignee = await client.RegisterAsync("EMP002");
        var adminToken = (await client.RegisterAsync("ADM001")).AccessToken();
        await CreateBookingAsync(client, ownerToken);
        var heldSpotId = Id(Assert.Single(await SpotsAsync(client, adminToken), spot => Status(spot) == "Booked"));
        var freeSpotId = heldSpotId == _first.Id ? _second.Id : _first.Id;

        using var assigned = await client.SendAdminSpotActionAsync(
            adminToken, heldSpotId, "assign", new { targetUserId = assignee.UserId(), reason = Reason });

        var result = await assigned.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("Occupied", result["spot"]!["status"]!.GetValue<string>());
        Assert.Equal("Booked", Status(SpotOf(await SpotsAsync(client, adminToken), freeSpotId)));
    }

    /// <summary>
    /// Единственное место: после отмены брони закрепление переходит брони из виртуальной очереди — место остаётся
    /// <c>Booked</c>, администратор видит уже новую бронь, карта получила сигнал о месте.
    /// </summary>
    [Fact]
    public async Task CancelPassesBookedSpotToQueuedBooking()
    {
        await App.AddFloorAsync("2", new ParkingSpot("2-1"));
        using var client = App.CreateClient();
        var adminToken = (await client.RegisterAsync("ADM001")).AccessToken();
        await client.OccupyAsync(App, (await client.RegisterAsync("EMP008")).AccessToken(), _first.Id);
        await client.OccupyAsync(App, (await client.RegisterAsync("EMP009")).AccessToken(), _second.Id);
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var queued = await client.RegisterAsync("EMP002");
        var bookingId = await CreateBookingAsync(client, ownerToken);
        var queuedBookingId = await CreateBookingAsync(client, queued.AccessToken());
        var heldSpotId = Id(Assert.Single(await SpotsAsync(client, adminToken), spot => Status(spot) == "Booked"));
        var signals = App.MapUpdates.Updates.Count;

        using var cancelled = await client.SendWithTokenAsync(
            HttpMethod.Delete, $"{BookingTests.BookingsPath}/{bookingId}", ownerToken);

        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        var spot = SpotOf(await SpotsAsync(client, adminToken), heldSpotId);
        Assert.Equal("Booked", Status(spot));
        Assert.Equal(queuedBookingId.ToString(), spot["heldBooking"]!["bookingId"]!.GetValue<string>());
        Assert.Equal("EMP002", spot["heldBooking"]!["employeeId"]!.GetValue<string>());
        Assert.Contains(App.MapUpdates.Updates.Skip(signals), update => update.SpotIds.Contains(heldSpotId));
    }

    private static async Task<Guid> CreateBookingAsync(HttpClient client, string accessToken)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Post, BookingTests.BookingsPath, accessToken);
        return Guid.Parse((await response.ReadJsonAsync(HttpStatusCode.Created))["id"]!.GetValue<string>());
    }

    private static async Task<JsonNode[]> SpotsAsync(HttpClient client, string accessToken)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, MapPath, accessToken);
        var map = await response.ReadJsonAsync(HttpStatusCode.OK);
        return map["floors"]!.AsArray().SelectMany(floor => floor!["spots"]!.AsArray()).Select(spot => spot!).ToArray();
    }

    private static JsonNode SpotOf(IEnumerable<JsonNode> spots, Guid spotId) =>
        spots.Single(spot => Id(spot) == spotId);

    private static Guid Id(JsonNode spot) => Guid.Parse(spot["id"]!.GetValue<string>());

    private static string Status(JsonNode spot) => spot["status"]!.GetValue<string>();
}
