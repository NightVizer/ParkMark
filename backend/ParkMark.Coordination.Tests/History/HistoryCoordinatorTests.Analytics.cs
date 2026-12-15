using ParkMark.Coordination.History;
using ParkMark.Coordination.Tests.Infrastructure;

namespace ParkMark.Coordination.Tests.History;

/// <summary>Отчёты администратора: загрузка по этажам и интервалам и запросы брони.</summary>
public sealed partial class HistoryCoordinatorTests
{
    /// <summary>
    /// Проверяет отчёт о загрузке: срезы этажей на начало каждого интервала восстанавливаются из истории переходов мест —
    /// до первого перехода место в статусе «до» этого перехода, после — в статусе «после» последнего; занятые и доступные
    /// места по этажам. Известное ограничение: закрытие места берётся по текущему состоянию, поэтому место, закрытое
    /// после окна, в окне не считается доступным.
    /// </summary>
    [Fact]
    public async Task OccupancyReportRestoresFloorLoadFromSpotTransitions()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var first = await _host.RegisterAsync("EMP001");
        var second = await _host.RegisterAsync("EMP002");
        var spotA = await _host.AddSpotAsync();
        var spotB = await _host.AddSpotAsync();
        var spotC = await _host.AddSpotAsync();
        _host.SetTime(Start.AddMinutes(30));
        var floorA = (await _host.OccupyAsync(first.Id, spotA)).Data!.Spot.FloorId;
        _host.SetTime(Start.AddMinutes(90));
        await _host.ReleaseAsync(first.Id, spotA);
        _host.SetTime(Start.AddMinutes(150));
        var floorB = (await _host.OccupyAsync(second.Id, spotB)).Data!.Spot.FloorId;
        _host.SetTime(Start.AddMinutes(200));
        var closed = (await _host.CloseSpotAsync(admin.Id, spotC)).Data!.Spot;

        var report = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start, Start.AddHours(3), 60));

        var floors = report.Data!.Floors;
        Assert.Equal(3, floors.Count);
        DateTimeOffset[] starts = [Start, Start.AddHours(1), Start.AddHours(2)];
        var a = floors.Single(floor => floor.FloorId == floorA);
        Assert.Equal("1", a.Number);
        Assert.Equal(starts, a.Buckets.Select(bucket => bucket.Start));
        Assert.Equal([0, 1, 0], a.Buckets.Select(bucket => bucket.Occupied));
        Assert.Equal([1, 0, 1], a.Buckets.Select(bucket => bucket.Available));
        var b = floors.Single(floor => floor.FloorId == floorB);
        Assert.Equal([0, 0, 0], b.Buckets.Select(bucket => bucket.Occupied));
        Assert.Equal([1, 1, 1], b.Buckets.Select(bucket => bucket.Available));
        var c = floors.Single(floor => floor.FloorId != floorA && floor.FloorId != floorB);
        Assert.Equal("3", c.Number);
        Assert.Equal([0, 0, 0], c.Buckets.Select(bucket => bucket.Occupied));
        Assert.Equal([0, 0, 0], c.Buckets.Select(bucket => bucket.Available));
        Assert.False(closed.IsActive);
    }

    /// <summary>
    /// Проверяет, что переходы места в один момент — освобождение администратором и автоматическое разрешение
    /// офлайн-конфликта тем же сценарием — складываются по цепочке статусов: после этого момента место занято автором
    /// конфликта, а не свободно.
    /// </summary>
    [Fact]
    public async Task SameInstantTransitionsAreChainedByStatus()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var author = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        _host.SetTime(Start.AddMinutes(10));
        await _host.OccupyAsync(occupant.Id, spotId);
        _host.SetTime(Start.AddMinutes(20));
        await _host.RegisterOccupyConflictAsync(author.Id, spotId, admin.Id);
        _host.SetTime(Start.AddMinutes(30));
        await _host.AdminReleaseSpotAsync(admin.Id, spotId, doNotAskOwner: true);
        _host.SetTime(Start.AddHours(2));

        var report = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start, Start.AddHours(2), 60));

        Assert.Equal(author.Id, (await _host.GetSpotAsync(admin.Id, spotId)).Occupant?.UserId);
        Assert.Equal([0, 1], Assert.Single(report.Data!.Floors).Buckets.Select(bucket => bucket.Occupied));
    }

    /// <summary>
    /// Проверяет, что место без истории в отчёте — в текущем статусе, а интервал отчёта по умолчанию — 60 минут;
    /// заданный интервал меняет начала срезов.
    /// </summary>
    [Fact]
    public async Task OccupancyReportUsesSixtyMinuteBucketByDefault()
    {
        var admin = await _host.RegisterAsync("ADM001");
        await _host.AddSpotAsync();

        var byDefault = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start, Start.AddMinutes(150)));
        var halfHour = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start, Start.AddHours(1), 30));

        var floor = Assert.Single(byDefault.Data!.Floors);
        Assert.Equal([Start, Start.AddHours(1), Start.AddHours(2)], floor.Buckets.Select(bucket => bucket.Start));
        Assert.All(floor.Buckets, bucket => Assert.Equal((0, 1), (bucket.Occupied, bucket.Available)));
        Assert.Equal(
            [Start, Start.AddMinutes(30)],
            Assert.Single(halfHour.Data!.Floors).Buckets.Select(bucket => bucket.Start));
    }

    /// <summary>
    /// Проверяет, что пустое или перевёрнутое окно отчёта и неположительный интервал — <c>validation_failed</c> у обоих
    /// отчётов.
    /// </summary>
    [Fact]
    public async Task EmptyOrInvertedReportWindowIsValidationFailed()
    {
        var admin = await _host.RegisterAsync("ADM001");
        await _host.AddSpotAsync();

        var emptyOccupancy = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start, Start));
        var invertedOccupancy = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start.AddHours(1), Start));
        var zeroBucket = await _host.GetOccupancyReportAsync(admin.Id, new AnalyticsRange(Start, Start.AddHours(1), 0));
        var emptyRequests = await _host.GetRequestReportAsync(admin.Id, Start, Start);
        var invertedRequests = await _host.GetRequestReportAsync(admin.Id, Start.AddHours(1), Start);

        Assert.Equal(CoordinationErrorCodes.ValidationFailed, emptyOccupancy.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, invertedOccupancy.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, zeroBucket.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, emptyRequests.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.ValidationFailed, invertedRequests.Error?.Code);
    }

    /// <summary>
    /// Проверяет отчёт по запросам за окно [from, to): принятые запросы брони и отказы «Мест нет», включая отказ без
    /// брони; другие отказы и записи вне окна не считаются.
    /// </summary>
    [Fact]
    public async Task RequestReportCountsAcceptedBookingsAndNoSpotsRefusals()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var early = await _host.RegisterAsync("EMP001");
        var refused = await _host.RegisterAsync("EMP002");
        var accepted = await _host.RegisterAsync("EMP003");
        var queued = await _host.RegisterAsync("EMP004");
        var late = await _host.RegisterAsync("EMP005");
        _host.RewindTime(Start.AddMinutes(-1));
        await _host.CreateBookingAsync(early.Id);
        _host.SetTime(Start);
        await _host.CreateBookingAsync(refused.Id);
        await _host.AddSpotAsync();
        _host.SetTime(Start.AddMinutes(1));
        await _host.CreateAcceptedBookingAsync(accepted.Id);
        _host.SetTime(Start.AddMinutes(2));
        var again = await _host.CreateBookingAsync(accepted.Id);
        _host.SetTime(Start.AddMinutes(3));
        await _host.CreateAcceptedBookingAsync(queued.Id);
        _host.SetTime(Start.AddMinutes(10));
        await _host.CreateAcceptedBookingAsync(late.Id);

        var report = await _host.GetRequestReportAsync(admin.Id, Start, Start.AddMinutes(10));

        Assert.Equal(CoordinationErrorCodes.BookingAlreadyActive, again.Error?.Code);
        Assert.Equal(new RequestAnalyticsView(2, 1), report.Data);
    }
}
