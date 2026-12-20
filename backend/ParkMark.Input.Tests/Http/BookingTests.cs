using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Coordination;
using ParkMark.Coordination.Bookings;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Бронь через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class BookingTests(PostgresDatabase database) : IAsyncLifetime
{
    /// <summary>Путь брони.</summary>
    internal const string BookingsPath = "/api/v1/bookings";
    /// <summary>Путь текущей брони.</summary>
    internal const string CurrentPath = "/api/v1/bookings/current";
    private const string AdminBookingsPath = "/api/v1/admin/bookings";

    /// <summary>Срок первого часа брони, созданной в начале теста.</summary>
    private static readonly DateTimeOffset FirstDeadline = InputTestApplication.StartTime.AddHours(1);

    private InputTestApplication? _app;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public async Task InitializeAsync() => _app = await InputTestApplication.StartAsync(database);

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Сотрудник бронирует место — <c>201</c>: бронь активна, срок — срок первого часа, продления нет, бронь не
    /// виртуальная. В <c>heldSpot</c> — место скрытого закрепления с этажом и статусом <c>Booked</c>: приложение хранит
    /// его, чтобы «Я приехал» работал без связи (ADR 0003).
    /// </summary>
    [Fact]
    public async Task CreateReturnsBookingWithFirstHourDeadlineAndHeldSpot()
    {
        var spot = new ParkingSpot("1-1");
        var floorId = await App.AddFloorAsync("1", spot);
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, BookingsPath, token);

        var booking = (await response.ReadJsonAsync(HttpStatusCode.Created)).AsObject();
        Assert.NotEqual(Guid.Empty, Guid.Parse(booking["id"]!.GetValue<string>()));
        Assert.Equal("Active", booking["status"]!.GetValue<string>());
        Assert.Equal(InputTestApplication.StartTime, booking["createdAt"]!.GetTime());
        Assert.Equal(FirstDeadline, booking["deadlineAt"]!.GetTime());
        Assert.False(booking["extensionOffered"]!.GetValue<bool>());
        Assert.False(booking["isVirtual"]!.GetValue<bool>());
        Assert.Null(booking["alternativeAddress"]);
        Assert.Equal(
            ["id", "status", "createdAt", "deadlineAt", "extensionOffered", "isVirtual", "alternativeAddress", "heldSpot"],
            booking.Select(property => property.Key));
        var held = booking["heldSpot"]!.AsObject();
        Assert.Equal(["spotId", "number", "floorId", "floorNumber", "status"], held.Select(property => property.Key));
        Assert.Equal(spot.Id.ToString(), held["spotId"]!.GetValue<string>());
        Assert.Equal("1-1", held["number"]!.GetValue<string>());
        Assert.Equal(floorId.ToString(), held["floorId"]!.GetValue<string>());
        Assert.Equal("1", held["floorNumber"]!.GetValue<string>());
        Assert.Equal("Booked", held["status"]!.GetValue<string>());
    }

    /// <summary>
    /// Без свободного незакреплённого места бронь попадает в виртуальную очередь с адресом запасной парковки и без места
    /// закрепления.
    /// </summary>
    [Fact]
    public async Task BookingWithoutUnheldSpotIsVirtualWithAlternativeAddress()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        await CreateBookingAsync(client, (await client.RegisterAsync("EMP001")).AccessToken());

        var booking = await CreateBookingAsync(client, (await client.RegisterAsync("EMP002")).AccessToken());

        Assert.True(booking["isVirtual"]!.GetValue<bool>());
        Assert.Equal(InputTestApplication.AlternativeAddress, booking["alternativeAddress"]!.GetValue<string>());
        Assert.True(booking.AsObject().ContainsKey("heldSpot"));
        Assert.Null(booking["heldSpot"]);
    }

    /// <summary>«Мест нет» при создании — <c>409 no_spots</c> с адресом запасной парковки.</summary>
    [Fact]
    public async Task CreateWithoutSpotsIsNoSpotsWithAlternativeAddress()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, BookingsPath, token);

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "no_spots");
        Assert.Equal(InputTestApplication.AlternativeAddress, problem.AlternativeAddress);
    }

    /// <summary>Текущая бронь — <c>200</c> с той же бронью, что вернуло создание.</summary>
    [Fact]
    public async Task CurrentReturnsActiveBooking()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        var created = await CreateBookingAsync(client, token);

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, CurrentPath, token);

        var current = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.True(JsonNode.DeepEquals(created, current), $"Текущая бронь {current} отличается от созданной {created}.");
    }

    /// <summary>Брони нет — <c>204</c> без тела.</summary>
    [Fact]
    public async Task CurrentWithoutBookingIsNoContent()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, CurrentPath, token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// После срока первого часа бронь показывает предложение продления; продление — <c>200</c>: бронь снова активна
    /// и ждёт ещё час от ответа. Место закрепления при этом прежнее.
    /// </summary>
    [Fact]
    public async Task ExtendAfterOfferReturnsExtendedBooking()
    {
        var spot = new ParkingSpot("1-1");
        await App.AddFloorAsync("1", spot);
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        var id = (await CreateBookingAsync(client, token))["id"]!.GetValue<string>();
        App.Time.SetUtcNow(FirstDeadline);
        await App.CallAsync<IBookingCoordinator, DueRunReport>(
            bookings => bookings.ProcessDueDeadlinesAsync(CancellationToken.None));
        token = (await client.LoginAsync("EMP001")).AccessToken();
        using var offeredResponse = await client.SendWithTokenAsync(HttpMethod.Get, CurrentPath, token);
        var offered = await offeredResponse.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("ExtensionOffered", offered["status"]!.GetValue<string>());
        Assert.True(offered["extensionOffered"]!.GetValue<bool>());
        Assert.Equal(spot.Id.ToString(), offered["heldSpot"]!["spotId"]!.GetValue<string>());
        App.Time.Advance(TimeSpan.FromMinutes(5));

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, $"{BookingsPath}/{id}/extend", token);

        var extended = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(id, extended["id"]!.GetValue<string>());
        Assert.Equal("Active", extended["status"]!.GetValue<string>());
        Assert.False(extended["extensionOffered"]!.GetValue<bool>());
        Assert.Equal(FirstDeadline.AddMinutes(5).AddHours(1), extended["deadlineAt"]!.GetTime());
        Assert.Equal(spot.Id.ToString(), extended["heldSpot"]!["spotId"]!.GetValue<string>());
        Assert.Equal("Booked", extended["heldSpot"]!["status"]!.GetValue<string>());
    }

    /// <summary>Продление до предложения — <c>409 extension_not_offered</c>.</summary>
    [Fact]
    public async Task ExtendWithoutOfferIsExtensionNotOffered()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        var id = (await CreateBookingAsync(client, token))["id"]!.GetValue<string>();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, $"{BookingsPath}/{id}/extend", token);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "extension_not_offered");
    }

    /// <summary>«Я приехал» — <c>200</c>: только теперь видны место с номером и этажом и время назначения.</summary>
    [Fact]
    public async Task ArriveRevealsSpotAndFloor()
    {
        var spot = new ParkingSpot("1-1");
        var floorId = await App.AddFloorAsync("1", spot);
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        var id = (await CreateBookingAsync(client, token))["id"]!.GetValue<string>();
        App.Time.Advance(TimeSpan.FromMinutes(20));
        token = (await client.LoginAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, $"{BookingsPath}/{id}/arrive", token);

        var arrival = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(id, arrival["bookingId"]!.GetValue<string>());
        Assert.Equal(InputTestApplication.StartTime.AddMinutes(20), arrival["assignedAt"]!.GetTime());
        var assigned = arrival["spot"]!;
        Assert.Equal(spot.Id.ToString(), assigned["spotId"]!.GetValue<string>());
        Assert.Equal("1-1", assigned["number"]!.GetValue<string>());
        Assert.Equal(floorId.ToString(), assigned["floorId"]!.GetValue<string>());
        Assert.Equal("1", assigned["floorNumber"]!.GetValue<string>());
        Assert.Equal("Occupied", assigned["status"]!.GetValue<string>());
    }

    /// <summary>«Я приехал» по чужой брони — <c>404 booking_not_found</c>: чужая бронь не отличается от несуществующей.</summary>
    [Fact]
    public async Task ArriveOnSomeoneElsesBookingIsBookingNotFound()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var id = (await CreateBookingAsync(client, (await client.RegisterAsync("EMP001")).AccessToken()))["id"]!.GetValue<string>();
        var stranger = (await client.RegisterAsync("EMP002")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, $"{BookingsPath}/{id}/arrive", stranger);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.NotFound, "booking_not_found");
    }

    /// <summary>
    /// «Мест нет» при «Я приехал» — <c>409 no_spots</c> с адресом запасной парковки, бронь отменена: текущей брони
    /// больше нет.
    /// </summary>
    [Fact]
    public async Task ArriveWithoutSpotIsNoSpotsWithAlternativeAddress()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        await CreateBookingAsync(client, (await client.RegisterAsync("EMP001")).AccessToken());
        var token = (await client.RegisterAsync("EMP002")).AccessToken();
        var id = (await CreateBookingAsync(client, token))["id"]!.GetValue<string>();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, $"{BookingsPath}/{id}/arrive", token);

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Conflict, "no_spots");
        Assert.Equal(InputTestApplication.AlternativeAddress, problem.AlternativeAddress);
        using var current = await client.SendWithTokenAsync(HttpMethod.Get, CurrentPath, token);
        Assert.Equal(HttpStatusCode.NoContent, current.StatusCode);
    }

    /// <summary>Отмена — <c>204</c>, повтор отмены — тоже <c>204</c>; текущей брони больше нет.</summary>
    [Fact]
    public async Task CancelAndRepeatedCancelAreNoContent()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        var id = (await CreateBookingAsync(client, token))["id"]!.GetValue<string>();

        using var first = await client.SendWithTokenAsync(HttpMethod.Delete, $"{BookingsPath}/{id}", token);
        using var repeated = await client.SendWithTokenAsync(HttpMethod.Delete, $"{BookingsPath}/{id}", token);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);
        Assert.Empty(await repeated.Content.ReadAsStringAsync());
        using var current = await client.SendWithTokenAsync(HttpMethod.Get, CurrentPath, token);
        Assert.Equal(HttpStatusCode.NoContent, current.StatusCode);
    }

    [Fact]
    public async Task AdminCancelPassesHoldToNextBookingAndNotifiesOwnerOnce()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var queuedToken = (await client.RegisterAsync("EMP002")).AccessToken();
        var admin = await client.RegisterAsync("ADM001");
        var booking = await CreateBookingAsync(client, ownerToken);
        var bookingId = Guid.Parse(booking["id"]!.GetValue<string>());
        var queuedBooking = await CreateBookingAsync(client, queuedToken);
        Assert.False(booking["isVirtual"]!.GetValue<bool>());
        Assert.True(queuedBooking["isVirtual"]!.GetValue<bool>());

        var path = $"{AdminBookingsPath}/{bookingId}";
        using var cancelled = await client.SendWithTokenAsync(HttpMethod.Delete, path, admin.AccessToken());
        using var repeated = await client.SendWithTokenAsync(HttpMethod.Delete, path, admin.AccessToken());
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);

        using var ownerCurrent = await client.SendWithTokenAsync(HttpMethod.Get, CurrentPath, ownerToken);
        Assert.Equal(HttpStatusCode.NoContent, ownerCurrent.StatusCode);
        using var queuedCurrent = await client.SendWithTokenAsync(HttpMethod.Get, CurrentPath, queuedToken);
        var assignedHold = await queuedCurrent.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(queuedBooking["id"]!.GetValue<string>(), assignedHold["id"]!.GetValue<string>());
        Assert.False(assignedHold["isVirtual"]!.GetValue<bool>());

        var notification = await client.SingleNotificationAsync(ownerToken);
        Assert.Equal("BookingEnded", notification["type"]!.GetValue<string>());
        Assert.Equal("Администратор отменил вашу бронь.", notification["body"]!.GetValue<string>());
        var ended = await App.CallAsync<IBookingRepository, Booking?>(repo => repo.GetByIdAsync(bookingId));
        Assert.NotNull(ended);
        Assert.Equal(BookingEndReason.AdminRequested, ended.EndReason);
        Assert.Null(ended.HeldSpotId);
        Assert.Null(await App.CallAsync<ISchedulerRepository, ScheduledTrigger?>(
            repo => repo.GetPendingBookingDeadlineAsync(bookingId)));
        Assert.Null(await App.CallAsync<ISchedulerRepository, ScheduledTrigger?>(
            repo => repo.GetPendingBookingReminderAsync(bookingId)));
        var history = await App.CallAsync<IHistoryRepository, HistoryEntry>(async repo =>
            Assert.Single((await repo.GetByDetailsKindAsync(HistoryDetailKind.Booking, cursor: null, limit: 10)).Items,
                entry => entry.ActionType == HistoryActionType.BookingCancelled && entry.BookingDetails?.BookingId == bookingId));
        Assert.Equal(admin.UserId(), history.InitiatorUserId);
    }

    [Fact]
    public async Task AdminCancelReturnsNotFoundForUnknownBookingAndConflictAfterArrival()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var adminToken = (await client.RegisterAsync("ADM001")).AccessToken();
        using var missing = await client.SendWithTokenAsync(HttpMethod.Delete, $"{AdminBookingsPath}/{Guid.NewGuid()}", adminToken);
        await ApiProblemAssert.ReadAsync(missing, HttpStatusCode.NotFound, "booking_not_found");

        var ownerToken = (await client.RegisterAsync("EMP001")).AccessToken();
        var bookingId = (await CreateBookingAsync(client, ownerToken))["id"]!.GetValue<string>();
        using var arrived = await client.SendWithTokenAsync(HttpMethod.Post, $"{BookingsPath}/{bookingId}/arrive", ownerToken);
        Assert.Equal(HttpStatusCode.OK, arrived.StatusCode);
        using var cancelled = await client.SendWithTokenAsync(HttpMethod.Delete, $"{AdminBookingsPath}/{bookingId}", adminToken);
        await ApiProblemAssert.ReadAsync(cancelled, HttpStatusCode.Conflict, "booking_not_active");
    }

    /// <summary>Бронирование без access-токена — <c>401 unauthenticated</c>.</summary>
    [Fact]
    public async Task CreateWithoutTokenIsUnauthenticated()
    {
        using var client = App.CreateClient();

        using var response = await client.PostAsync(BookingsPath, content: null);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    private static async Task<JsonNode> CreateBookingAsync(HttpClient client, string accessToken)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Post, BookingsPath, accessToken);
        return await response.ReadJsonAsync(HttpStatusCode.Created);
    }
}
