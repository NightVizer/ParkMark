using System.Globalization;
using System.Net;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Загрузка этажей и число запросов брони через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class AdminAnalyticsTests(PostgresDatabase database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = InputTestApplication.StartTime;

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
    /// Загрузка — <c>200</c>: по каждому этажу ряд интервалов заданной длины с занятыми и доступными местами на начало
    /// интервала. Место, занятое через 30 минут, в первом часе свободно, во втором занято.
    /// </summary>
    [Fact]
    public async Task OccupancyShowsFloorLoadByBuckets()
    {
        var spot = new ParkingSpot("1-1");
        var floorId = await App.AddFloorAsync("1", spot);
        using var client = App.CreateClient();
        App.Time.Advance(TimeSpan.FromMinutes(30));
        await client.OccupyAsync(App, (await client.RegisterAsync("EMP001")).AccessToken(), spot.Id);
        App.Time.SetUtcNow(Start.AddHours(2));
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Get, $"/api/v1/admin/analytics/occupancy?from={Query(Start)}&to={Query(Start.AddHours(2))}&bucketMinutes=60", admin);

        var report = await response.ReadJsonAsync(HttpStatusCode.OK);
        var floor = Assert.Single(report["floors"]!.AsArray())!;
        Assert.Equal(floorId.ToString(), floor["floorId"]!.GetValue<string>());
        Assert.Equal("1", floor["number"]!.GetValue<string>());
        var buckets = floor["buckets"]!.AsArray();
        Assert.Equal([Start, Start.AddHours(1)], buckets.Select(bucket => bucket!["start"]!.GetTime()));
        Assert.Equal([0, 1], buckets.Select(bucket => bucket!["occupied"]!.GetValue<int>()));
        Assert.Equal([1, 0], buckets.Select(bucket => bucket!["available"]!.GetValue<int>()));
    }

    /// <summary>
    /// Запросы брони — <c>200</c>: число принятых запросов и отказов «Мест нет» за окно, включая отказ без брони.
    /// </summary>
    [Fact]
    public async Task RequestsCountAcceptedBookingsAndNoSpotsRefusals()
    {
        using var client = App.CreateClient();
        var refused = (await client.RegisterAsync("EMP001")).AccessToken();
        using (var noSpots = await client.SendWithTokenAsync(HttpMethod.Post, "/api/v1/bookings", refused))
            await ApiProblemAssert.ReadAsync(noSpots, HttpStatusCode.Conflict, "no_spots");
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        var accepted = (await client.RegisterAsync("EMP002")).AccessToken();
        using (var booking = await client.SendWithTokenAsync(HttpMethod.Post, "/api/v1/bookings", accepted))
            await booking.ReadJsonAsync(HttpStatusCode.Created);
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Get, $"/api/v1/admin/analytics/requests?from={Query(Start)}&to={Query(Start.AddHours(1))}", admin);

        var report = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(["succeeded", "refusedNoSpots"], report.AsObject().Select(property => property.Key));
        Assert.Equal(1, report["succeeded"]!.GetValue<int>());
        Assert.Equal(1, report["refusedNoSpots"]!.GetValue<int>());
    }

    /// <summary>Перевёрнутое окно отчёта (<c>to</c> раньше <c>from</c>) — <c>400 validation_failed</c> от координации.</summary>
    [Theory]
    [InlineData("occupancy")]
    [InlineData("requests")]
    public async Task InvertedWindowIsValidationFailed(string report)
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Get, $"/api/v1/admin/analytics/{report}?from={Query(Start.AddHours(1))}&to={Query(Start)}", admin);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
    }

    /// <summary>Без <c>from</c> или <c>to</c> — <c>400 validation_failed</c> с именем пропущенного параметра.</summary>
    [Theory]
    [InlineData("occupancy", "from")]
    [InlineData("occupancy", "to")]
    [InlineData("requests", "from")]
    [InlineData("requests", "to")]
    public async Task MissingWindowBoundIsValidationFailed(string report, string missing)
    {
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();
        var present = missing == "from" ? $"to={Query(Start)}" : $"from={Query(Start)}";

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, $"/api/v1/admin/analytics/{report}?{present}", admin);

        var problem = await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal([missing], Assert.IsType<Dictionary<string, string[]>>(problem.Errors).Keys);
    }

    /// <summary>
    /// Загрузка с окном ровно на 10 000 интервалов — <c>200</c> с 10 000 срезами; на 10 001 —
    /// <c>400 validation_failed</c> с полем <c>bucketMinutes</c>.
    /// </summary>
    [Fact]
    public async Task OccupancyOverTenThousandBucketsIsValidationFailedOnBucketMinutes()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var admin = (await client.RegisterAsync("ADM001")).AccessToken();

        using var atLimit = await client.SendWithTokenAsync(
            HttpMethod.Get,
            $"/api/v1/admin/analytics/occupancy?from={Query(Start)}&to={Query(Start.AddMinutes(10_000))}&bucketMinutes=1",
            admin);
        using var overLimit = await client.SendWithTokenAsync(
            HttpMethod.Get,
            $"/api/v1/admin/analytics/occupancy?from={Query(Start)}&to={Query(Start.AddMinutes(10_001))}&bucketMinutes=1",
            admin);

        var report = await atLimit.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal(10_000, Assert.Single(report["floors"]!.AsArray())!["buckets"]!.AsArray().Count);
        var problem = await ApiProblemAssert.ReadAsync(overLimit, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(["bucketMinutes"], Assert.IsType<Dictionary<string, string[]>>(problem.Errors).Keys);
    }

    private static string Query(DateTimeOffset time) =>
        Uri.EscapeDataString(time.ToString("O", CultureInfo.InvariantCulture));
}
