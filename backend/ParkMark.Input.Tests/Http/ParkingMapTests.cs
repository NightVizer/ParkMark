using System.Net;
using ParkMark.Coordination;
using ParkMark.Coordination.Bookings;
using ParkMark.DataAccess.Mappings;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Карта парковки через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ParkingMapTests(PostgresDatabase database) : IAsyncLifetime
{
    private const string MapPath = "/api/v1/parking/map";

    private readonly ParkingSpot _charging = new("1-1", [SpotTag.ElectricVehicleCharging]);
    private readonly ParkingSpot _closed = new("1-2", initialStatus: SpotStatus.Unavailable);
    private readonly ParkingSpot _disability = new("2-1", [SpotTag.Invalid]);
    private readonly ParkingSpot _plain = new("2-2");
    private readonly ParkingSpot _other = new("2-3");

    private InputTestApplication? _app;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <summary>Парковка с двумя этажами; второй этаж передан первым — карта всё равно упорядочивает по номеру.</summary>
    public async Task InitializeAsync() => _app = await InputTestApplication.StartAsync(
        database,
        floors: [("2", [_other, _disability, _plain]), ("1", [_closed, _charging])]);

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Сотрудник получает карту — <c>200</c>: парковка, время сервера, этажи и места по номеру, статус места строкой,
    /// признак закрытия, метки места с GUID справочника и подписью, что подходит сотруднику и его вместимость N.
    /// </summary>
    [Fact]
    public async Task EmployeeSeesFloorsSpotsTagsAndCapacity()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        await client.OccupyAsync(App, (await client.RegisterAsync("EMP002")).AccessToken(), _other.Id);
        App.Time.Advance(TimeSpan.FromMinutes(7));

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, MapPath, token);

        var map = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(App.ParkingId.ToString(), map["parkingId"]!.GetValue<string>());
        Assert.Equal("Тестовая парковка", map["name"]!.GetValue<string>());
        Assert.Equal(App.Time.GetUtcNow(), map["serverTime"]!.GetTime());
        var floors = map["floors"]!.AsArray();
        Assert.All(floors, floor => Assert.NotEqual(Guid.Empty, Guid.Parse(floor!["id"]!.GetValue<string>())));
        Assert.Equal(["1", "2"], floors.Select(floor => floor!["number"]!.GetValue<string>()));
        var spots = floors.SelectMany(floor => floor!["spots"]!.AsArray()).Select(spot => spot!).ToArray();
        Assert.Equal(["1-1", "1-2", "2-1", "2-2", "2-3"], spots.Select(spot => spot["number"]!.GetValue<string>()));
        Assert.Equal(
            [_charging.Id, _closed.Id, _disability.Id, _plain.Id, _other.Id],
            spots.Select(spot => Guid.Parse(spot["id"]!.GetValue<string>())));
        Assert.Equal(["Free", "Unavailable", "Free", "Free", "Occupied"], spots.Select(spot => spot["status"]!.GetValue<string>()));
        Assert.Equal([true, false, true, true, true], spots.Select(spot => spot["isActive"]!.GetValue<bool>()));
        Assert.Equal([true, false, false, true, false], spots.Select(spot => spot["availableForMe"]!.GetValue<bool>()));
        Assert.All(spots, spot => Assert.False(spot["isMine"]!.GetValue<bool>()));
        Assert.Equal(2, map["availableForMe"]!.GetValue<int>());

        var chargingTag = Assert.Single(spots[0]["properties"]!.AsArray())!;
        Assert.Equal(LookupMapping.SpotTagId(SpotTag.ElectricVehicleCharging).ToString(), chargingTag["id"]!.GetValue<string>());
        Assert.Equal("Зарядное место", chargingTag["name"]!.GetValue<string>());
        var disabilityTag = Assert.Single(spots[2]["properties"]!.AsArray())!;
        Assert.Equal(LookupMapping.SpotTagId(SpotTag.Invalid).ToString(), disabilityTag["id"]!.GetValue<string>());
        Assert.Equal("Место для людей с инвалидностью", disabilityTag["name"]!.GetValue<string>());
        Assert.Empty(spots[3]["properties"]!.AsArray());

        Assert.Null(map["my"]!["booking"]);
        Assert.Null(map["my"]!["occupiedSpot"]);
    }

    /// <summary>Своё занятое место отмечено на карте и показано в своём состоянии ссылкой на место со статусом строкой.</summary>
    [Fact]
    public async Task MapShowsMyOccupiedSpot()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        await client.OccupyAsync(App, token, _plain.Id);

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, MapPath, token);

        var map = await response.ReadJsonAsync(HttpStatusCode.OK);
        var secondFloor = map["floors"]![1]!;
        var spots = secondFloor["spots"]!.AsArray();
        Assert.Equal([false, true, false], spots.Select(spot => spot!["isMine"]!.GetValue<bool>()));
        var occupied = map["my"]!["occupiedSpot"]!;
        Assert.Equal(_plain.Id.ToString(), occupied["spotId"]!.GetValue<string>());
        Assert.Equal("2-2", occupied["number"]!.GetValue<string>());
        Assert.Equal(secondFloor["id"]!.GetValue<string>(), occupied["floorId"]!.GetValue<string>());
        Assert.Equal("2", occupied["floorNumber"]!.GetValue<string>());
        Assert.Equal("Occupied", occupied["status"]!.GetValue<string>());
        Assert.Null(map["my"]!["booking"]);
    }

    /// <summary>
    /// Своя бронь на карте — со сроком первого часа, статусом строкой и местом закрепления в <c>heldSpot</c>, как в
    /// ответе брони (ADR 0003).
    /// </summary>
    [Fact]
    public async Task MapShowsMyBookingWithHeldSpot()
    {
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP001");
        var booking = await App.CallAsync<IBookingCoordinator, ScenarioResult<BookingView>>(
            bookings => bookings.CreateAsync(auth.UserId(), CancellationToken.None));
        Assert.Null(booking.Error);

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, MapPath, auth.AccessToken());

        var map = await response.ReadJsonAsync(HttpStatusCode.OK);
        var mine = map["my"]!["booking"]!.AsObject();
        Assert.Equal(booking.Data!.Id.ToString(), mine["id"]!.GetValue<string>());
        Assert.Equal("Active", mine["status"]!.GetValue<string>());
        Assert.Equal(InputTestApplication.StartTime, mine["createdAt"]!.GetTime());
        Assert.Equal(InputTestApplication.StartTime.AddHours(1), mine["deadlineAt"]!.GetTime());
        Assert.False(mine["extensionOffered"]!.GetValue<bool>());
        Assert.False(mine["isVirtual"]!.GetValue<bool>());
        Assert.Null(mine["alternativeAddress"]);
        Assert.Equal(
            ["id", "status", "createdAt", "deadlineAt", "extensionOffered", "isVirtual", "alternativeAddress", "heldSpot"],
            mine.Select(property => property.Key));
        var booked = Assert.Single(
            map["floors"]!.AsArray().SelectMany(floor => floor!["spots"]!.AsArray()),
            spot => spot!["status"]!.GetValue<string>() == "Booked");
        Assert.Equal(booked!["id"]!.GetValue<string>(), mine["heldSpot"]!["spotId"]!.GetValue<string>());
        Assert.Equal("Booked", mine["heldSpot"]!["status"]!.GetValue<string>());
        Assert.Null(map["my"]!["occupiedSpot"]);
        Assert.All(
            map["floors"]!.AsArray().SelectMany(floor => floor!["spots"]!.AsArray()),
            spot => Assert.NotEqual("Occupied", spot!["status"]!.GetValue<string>()));
    }

    /// <summary>
    /// Кто занимает место, видит только администратор: сотрудник получает <c>occupant</c> = <c>null</c> и ни ФИО, ни
    /// ID сотрудника занимающего, администратор — ID пользователя, ID сотрудника, ФИО и время занятия.
    /// </summary>
    [Fact]
    public async Task OnlyAdministratorSeesOccupant()
    {
        using var client = App.CreateClient();
        var occupant = await client.RegisterAsync("EMP021", "Занятов", "Олег", "Петрович");
        await client.OccupyAsync(App, occupant.AccessToken(), _plain.Id);
        var employeeToken = (await client.RegisterAsync("EMP022")).AccessToken();
        var adminToken = (await client.RegisterAsync("ADM001", "Админов", "Пётр")).AccessToken();
        App.Time.Advance(TimeSpan.FromMinutes(5));

        using var employeeResponse = await client.SendWithTokenAsync(HttpMethod.Get, MapPath, employeeToken);
        using var adminResponse = await client.SendWithTokenAsync(HttpMethod.Get, MapPath, adminToken);

        var employeeText = await employeeResponse.Content.ReadAsStringAsync();
        var employeeMap = await employeeResponse.ReadJsonAsync(HttpStatusCode.OK);
        Assert.All(
            employeeMap["floors"]!.AsArray().SelectMany(floor => floor!["spots"]!.AsArray()),
            spot => Assert.Null(spot!["occupant"]));
        Assert.DoesNotContain("Занятов", employeeText);
        Assert.DoesNotContain("EMP021", employeeText);

        var seen = (await adminResponse.ReadJsonAsync(HttpStatusCode.OK))["floors"]![1]!["spots"]![1]!["occupant"]!;
        Assert.Equal(occupant.UserId().ToString(), seen["userId"]!.GetValue<string>());
        Assert.Equal("EMP021", seen["employeeId"]!.GetValue<string>());
        Assert.Equal("Занятов Олег Петрович", seen["fullName"]!.GetValue<string>());
        Assert.Equal(InputTestApplication.StartTime, seen["occupiedAt"]!.GetTime());
    }

    /// <summary>Карта без access-токена — <c>401 unauthenticated</c>.</summary>
    [Fact]
    public async Task MapWithoutTokenIsUnauthenticated()
    {
        using var client = App.CreateClient();

        using var response = await client.GetAsync(MapPath);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    /// <summary>
    /// Место с меткой, добавленное на новом этаже к уже сохранённой парковке, показано на карте со своей меткой и не
    /// подходит сотруднику без метки инвалидности (ВР11).
    /// </summary>
    [Fact]
    public async Task SpotAddedAfterParkingCreationShowsItsTags()
    {
        var added = new ParkingSpot("3-1", [SpotTag.Invalid]);
        await App.AddFloorAsync("3", added);
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, MapPath, token);

        var map = await response.ReadJsonAsync(HttpStatusCode.OK);
        var spot = map["floors"]!.AsArray()
            .SelectMany(floor => floor!["spots"]!.AsArray())
            .Single(spot => spot!["id"]!.GetValue<string>() == added.Id.ToString())!;
        var tag = Assert.Single(spot["properties"]!.AsArray())!;
        Assert.Equal(LookupMapping.SpotTagId(SpotTag.Invalid).ToString(), tag["id"]!.GetValue<string>());
        Assert.Equal("Место для людей с инвалидностью", tag["name"]!.GetValue<string>());
        Assert.False(spot["availableForMe"]!.GetValue<bool>());
    }
}
