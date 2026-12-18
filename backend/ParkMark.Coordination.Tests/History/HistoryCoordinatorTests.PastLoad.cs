using System.Collections.Concurrent;
using ParkMark.Coordination.History;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;

namespace ParkMark.Coordination.Tests.History;

/// <summary>
/// Отчёт о загрузке: предел числа интервалов (Р11) и состав мест на начало прошлых интервалов — время создания места и
/// закрытие места по истории действий администратора (Р12).
/// </summary>
public sealed partial class HistoryCoordinatorTests
{
    /// <summary>
    /// Проверяет предел отчёта о загрузке: окно ровно на 10 000 интервалов строится, на 10 001 — в том числе при интервале
    /// по умолчанию — <c>validation_failed</c> с полем <c>bucketMinutes</c>, и история при этом не читается.
    /// </summary>
    [Fact]
    public async Task OccupancyReportAllowsTenThousandBucketsAndRejectsMoreBeforeReadingHistory()
    {
        ConcurrentQueue<string> calls = null!;
        await using var host = await CoordinationTestHost.StartAsync(
            database, services => calls = RecordingHistoryCalls.Install(services));
        var admin = await host.RegisterAsync("ADM001");
        await host.AddSpotAsync();

        var atLimit = await host.GetOccupancyReportAsync(
            admin.Id, new AnalyticsRange(Start, Start.AddMinutes(10_000), 1));
        calls.Clear();
        var overLimit = await host.GetOccupancyReportAsync(
            admin.Id, new AnalyticsRange(Start, Start.AddMinutes(10_000).AddTicks(1), 1));
        var overDefault = await host.GetOccupancyReportAsync(
            admin.Id, new AnalyticsRange(Start, Start.AddHours(10_000).AddMinutes(1)));

        Assert.Equal(10_000, Assert.Single(atLimit.Data!.Floors).Buckets.Count);
        var bucketError = new ScenarioError(CoordinationErrorCodes.ValidationFailed, Field: "bucketMinutes");
        Assert.Equal(bucketError, overLimit.Error);
        Assert.Equal(bucketError, overDefault.Error);
        Assert.Empty(calls);
    }

    /// <summary>
    /// Проверяет, что место, созданное внутри окна, отсутствует в срезах интервалов, начавшихся до его создания, и есть
    /// в срезе интервала, начавшегося в момент создания, и позже; место без времени создания (старые данные) — во всех
    /// срезах, как раньше.
    /// </summary>
    [Fact]
    public async Task SpotCreatedInsideWindowIsAbsentFromEarlierBuckets()
    {
        var admin = await _host.RegisterAsync("ADM001");
        await _host.AddSpotAsync();
        _host.SetTime(Start.AddHours(1));
        await _host.AddSpotAsync(createdAt: _host.Time.GetUtcNow());
        _host.SetTime(Start.AddMinutes(90));
        await _host.AddSpotAsync(createdAt: _host.Time.GetUtcNow());
        _host.SetTime(Start.AddHours(3));

        var report = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start, Start.AddHours(3), 60));

        var floors = report.Data!.Floors;
        Assert.Equal([1, 1, 1], Available(floors, "1"));
        Assert.Equal([0, 1, 1], Available(floors, "2"));
        Assert.Equal([0, 0, 1], Available(floors, "3"));
        Assert.All(floors.SelectMany(floor => floor.Buckets), bucket => Assert.Equal(0, bucket.Occupied));
    }

    /// <summary>
    /// Проверяет, что закрытие места на начало интервала берётся из истории действий администратора, а не из текущего
    /// состояния. Место занято, закрыто занятым, освобождено владельцем, открыто внутри окна и снова закрыто после окна:
    /// до закрытия и после открытия оно доступно, между ними — нет. Вопрос владельцу о другом занятом месте закрытием
    /// не считается.
    /// </summary>
    [Fact]
    public async Task SpotClosingIsTakenFromAdminHistoryNotFromCurrentState()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var first = await _host.RegisterAsync("EMP001");
        var second = await _host.RegisterAsync("EMP002");
        var closed = await _host.AddSpotAsync();
        var asked = await _host.AddSpotAsync();
        _host.SetTime(Start.AddMinutes(10));
        await _host.OccupyAsync(first.Id, closed);
        await _host.OccupyAsync(second.Id, asked);
        _host.SetTime(Start.AddMinutes(70));
        Assert.Null((await _host.CloseSpotAsync(admin.Id, closed)).Error);
        Assert.Null((await _host.AdminReleaseSpotAsync(admin.Id, asked)).Error);
        _host.SetTime(Start.AddMinutes(100));
        await _host.ReleaseAsync(first.Id, closed);
        await _host.ReleaseAsync(second.Id, asked);
        _host.SetTime(Start.AddMinutes(130));
        Assert.Null((await _host.ReopenSpotAsync(admin.Id, closed)).Error);
        _host.SetTime(Start.AddMinutes(250));
        Assert.Null((await _host.CloseSpotAsync(admin.Id, closed)).Error);

        var report = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start, Start.AddHours(4), 60));

        var floors = report.Data!.Floors;
        Assert.Equal([0, 1, 0, 0], Occupied(floors, "1"));
        Assert.Equal([1, 0, 0, 1], Available(floors, "1"));
        Assert.Equal([0, 1, 0, 0], Occupied(floors, "2"));
        Assert.Equal([1, 0, 1, 1], Available(floors, "2"));
    }

    /// <summary>
    /// Проверяет записи действий администратора без вида действия (сделанные до его появления): закрытием считается
    /// только переход «свободно → недоступно», открытием — «недоступно → свободно». Место, закрытое такой записью
    /// внутри окна и закрытое сейчас, до записи доступно. Место, открытое такой записью, до неё закрыто. Запись
    /// «занято → занято» не отличить от вопроса владельцу: она закрытием не считается, и у места без других записей
    /// закрытие текущее.
    /// </summary>
    [Fact]
    public async Task AdminRecordWithoutKindClosesSpotOnlyByFreeToUnavailable()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var employee = await _host.RegisterAsync("EMP001");
        var closed = await _host.AddSpotAsync(spot => spot.SetActive(false));
        var reopened = await _host.AddSpotAsync();
        var occupied = await _host.AddSpotAsync(spot => spot.Occupy(employee.Id, Start, []));
        await _host.AddAdminRecordWithoutKindAsync(
            closed, Start.AddMinutes(90), SpotStatus.Free, SpotStatus.Unavailable);
        await _host.AddAdminRecordWithoutKindAsync(
            reopened, Start.AddMinutes(90), SpotStatus.Unavailable, SpotStatus.Free);
        await _host.AddAdminRecordWithoutKindAsync(
            occupied, Start.AddMinutes(30), SpotStatus.Occupied, SpotStatus.Occupied);
        _host.SetTime(Start.AddMinutes(100));
        await _host.ReleaseAsync(employee.Id, occupied);
        _host.SetTime(Start.AddHours(3));

        var report = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start, Start.AddHours(3), 60));

        var floors = report.Data!.Floors;
        Assert.Equal([1, 1, 0], Available(floors, "1"));
        Assert.Equal([0, 0, 1], Available(floors, "2"));
        Assert.Equal([1, 1, 0], Occupied(floors, "3"));
        Assert.Equal([0, 0, 1], Available(floors, "3"));
    }

    private static int[] Available(IReadOnlyList<FloorLoadView> floors, string number) =>
        floors.Single(floor => floor.Number == number).Buckets.Select(bucket => bucket.Available).ToArray();

    private static int[] Occupied(IReadOnlyList<FloorLoadView> floors, string number) =>
        floors.Single(floor => floor.Number == number).Buckets.Select(bucket => bucket.Occupied).ToArray();
}
