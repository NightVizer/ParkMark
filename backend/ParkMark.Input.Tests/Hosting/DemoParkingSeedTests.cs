using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Hosting;

/// <summary>
/// Демо-парковка из подготовки базы (<c>--prepare-database --seed-demo-parking</c>), как её видит сотрудник на карте.
/// Схема этажа фронтенда — 99 позиций, место ставится на позицию по номеру; виды мест повторяют макет фронтенда.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class DemoParkingSeedTests(PostgresDatabase database)
{
    private const string MapPath = "/api/v1/parking/map";

    private static readonly int[] Charging = [7, 8, 9, 70, 71, 72];
    private static readonly int[] Disability = [25, 26, 51, 52];
    private static readonly int[] Mutual = [64, 65, 66, 67, 68, 75, 76, 77, 78, 79, 80, 81, 95, 96, 97, 98, 99];

    /// <summary>
    /// На пустой базе сид создаёт этажи «1», «-1», «-2», на каждом места «1»…«99»: зарядные, для людей с
    /// инвалидностью и общие — на позициях макета, остальные — обычные свободные.
    /// </summary>
    [Fact]
    public async Task EmptyDatabaseGetsThreeFloorsOfNinetyNineSpotsLaidOutLikeTheFloorPlan()
    {
        await using var app = await InputTestApplication.StartWithoutParkingAsync(database);

        await app.PrepareDatabaseAsync(seedDemoParking: true);

        var floors = await ReadFloorsAsync(app);
        Assert.Equal(["-1", "-2", "1"], floors.Select(floor => floor["number"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.All(floors, floor =>
        {
            var spots = floor["spots"]!.AsArray().Select(spot => spot!).ToArray();
            Assert.Equal(
                Enumerable.Range(1, 99).Select(number => number.ToString()).Order(StringComparer.Ordinal),
                spots.Select(spot => spot["number"]!.GetValue<string>()).Order(StringComparer.Ordinal));
            Assert.All(spots, spot =>
            {
                var number = int.Parse(spot["number"]!.GetValue<string>());
                var properties = spot["properties"]!.AsArray().Select(tag => tag!["name"]!.GetValue<string>()).ToArray();
                var expected = Charging.Contains(number) ? ("Free", "Зарядное место")
                    : Disability.Contains(number) ? ("Free", "Место для людей с инвалидностью")
                    : Mutual.Contains(number) ? ("Mutual", null)
                    : ("Free", (string?)null);
                Assert.Equal(expected.Item1, spot["status"]!.GetValue<string>());
                Assert.Equal(expected.Item2 is null ? [] : [expected.Item2], properties);
            });
        });
    }

    /// <summary>Парковка с этим ID уже есть — сид её не трогает: на карте прежние этажи и места.</summary>
    [Fact]
    public async Task ExistingParkingIsLeftAsIs()
    {
        await using var app = await InputTestApplication.StartAsync(
            database,
            floors: [("1", [new ParkingSpot("A1"), new ParkingSpot("A2")])]);

        await app.PrepareDatabaseAsync(seedDemoParking: true);

        var floor = Assert.Single(await ReadFloorsAsync(app));
        Assert.Equal("1", floor["number"]!.GetValue<string>());
        Assert.Equal(["A1", "A2"], floor["spots"]!.AsArray().Select(spot => spot!["number"]!.GetValue<string>()));
    }

    /// <summary>Повторный сид ничего не добавляет: по-прежнему три этажа по 99 мест.</summary>
    [Fact]
    public async Task RepeatedSeedAddsNothing()
    {
        await using var app = await InputTestApplication.StartWithoutParkingAsync(database);
        await app.PrepareDatabaseAsync(seedDemoParking: true);

        await app.PrepareDatabaseAsync(seedDemoParking: true);

        var floors = await ReadFloorsAsync(app);
        Assert.Equal(3, floors.Length);
        Assert.All(floors, floor => Assert.Equal(99, floor["spots"]!.AsArray().Count));
    }

    private static async Task<JsonObject[]> ReadFloorsAsync(InputTestApplication app)
    {
        using var client = app.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, MapPath, token);
        var map = await response.ReadJsonAsync(HttpStatusCode.OK);
        return map["floors"]!.AsArray().Select(floor => floor!.AsObject()).ToArray();
    }
}
