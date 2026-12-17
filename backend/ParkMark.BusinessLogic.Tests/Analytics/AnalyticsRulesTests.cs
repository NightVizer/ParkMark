using ParkMark.BusinessLogic.Analytics;
using ParkMark.BusinessLogic.Tests.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Analytics;

/// <summary>Проверяет занятость по этажам и интервалам и подсчёт запросов брони через контракт <see cref="IAnalyticsRules"/>.</summary>
public sealed class AnalyticsRulesTests
{
    private static readonly DateTimeOffset From = new(2026, 12, 7, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly AnalyticsWindow Window = new(From, To);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    private readonly IAnalyticsRules _rules = BusinessLogicServices.Get<IAnalyticsRules>();

    // ---------- Занятость ----------

    /// <summary>Проверяет, что занятое место и место «под вопросом» входят в занятость, но не в доступные места.</summary>
    [Fact]
    public void OccupiedAndQuestionedSpotsAreOccupied()
    {
        var floorId = Guid.NewGuid();
        var snapshot = Snapshot(floorId, From, Spot(SpotStatus.Occupied), Spot(SpotStatus.Questioned));

        var report = _rules.CalculateOccupancy(Window, Hour, [snapshot]);

        Assert.Equal(AnalyticsRuleOutcome.Ok, report.Outcome);
        var sample = Assert.Single(report.Load);
        Assert.Equal(2, sample.Occupied);
        Assert.Equal(0, sample.Available);
    }

    /// <summary>Проверяет, что занятое место, закрытое без освобождения, остаётся занятым и не становится доступным.</summary>
    [Fact]
    public void ClosedWhileOccupiedSpotIsOccupiedNotAvailable()
    {
        var snapshot = Snapshot(Guid.NewGuid(), From, Spot(SpotStatus.Occupied, isActive: false));

        var sample = Assert.Single(_rules.CalculateOccupancy(Window, Hour, [snapshot]).Load);

        Assert.Equal(1, sample.Occupied);
        Assert.Equal(0, sample.Available);
    }

    /// <summary>Проверяет, что каждое активное свободное место доступно.</summary>
    [Fact]
    public void FreeActiveSpotsAreAvailable()
    {
        var snapshot = Snapshot(Guid.NewGuid(), From, Spot(SpotStatus.Free), Spot(SpotStatus.Free), Spot(SpotStatus.Occupied));

        var sample = Assert.Single(_rules.CalculateOccupancy(Window, Hour, [snapshot]).Load);

        Assert.Equal(1, sample.Occupied);
        Assert.Equal(2, sample.Available);
    }

    /// <summary>Проверяет, что общие и закрытые места не доступны и не заняты.</summary>
    [Fact]
    public void SharedAndClosedSpotsAreNeitherAvailableNorOccupied()
    {
        var snapshot = Snapshot(
            Guid.NewGuid(),
            From,
            Spot(SpotStatus.Mutual),
            Spot(SpotStatus.Unavailable, isActive: false),
            Spot(SpotStatus.Free, isActive: false));

        var sample = Assert.Single(_rules.CalculateOccupancy(Window, Hour, [snapshot]).Load);

        Assert.Equal(0, sample.Occupied);
        Assert.Equal(0, sample.Available);
    }

    /// <summary>Проверяет, что у этажа без мест срез с нулевой загрузкой, а не пропуск.</summary>
    [Fact]
    public void EmptyFloorGivesZeroSample()
    {
        var floorId = Guid.NewGuid();

        var sample = Assert.Single(_rules.CalculateOccupancy(Window, Hour, [Snapshot(floorId, From)]).Load);

        Assert.Equal(floorId, sample.FloorId);
        Assert.Equal(From, sample.BucketStart);
        Assert.Equal(0, sample.Occupied);
        Assert.Equal(0, sample.Available);
    }

    /// <summary>Проверяет, что загрузка разбита по этажам и интервалам и упорядочена по этажу, затем по началу интервала.</summary>
    [Fact]
    public void LoadIsSplitByFloorAndBucketInOrder()
    {
        var (first, second) = OrderedFloorIds();
        var snapshots = new[]
        {
            Snapshot(second, From.Add(Hour), Spot(SpotStatus.Free)),
            Snapshot(first, From.Add(Hour), Spot(SpotStatus.Occupied), Spot(SpotStatus.Occupied)),
            Snapshot(second, From, Spot(SpotStatus.Occupied)),
            Snapshot(first, From, Spot(SpotStatus.Free), Spot(SpotStatus.Occupied))
        };

        var report = _rules.CalculateOccupancy(Window, Hour, snapshots);

        Assert.Equal(AnalyticsRuleOutcome.Ok, report.Outcome);
        Assert.Collection(
            report.Load,
            sample => AssertSample(sample, first, From, occupied: 1, available: 1),
            sample => AssertSample(sample, first, From.Add(Hour), occupied: 2, available: 0),
            sample => AssertSample(sample, second, From, occupied: 1, available: 0),
            sample => AssertSample(sample, second, From.Add(Hour), occupied: 0, available: 1));
    }

    /// <summary>Проверяет, что отсутствующий срез пропускается и не превращается в нулевую загрузку.</summary>
    [Fact]
    public void MissingSnapshotIsSkipped()
    {
        var floorId = Guid.NewGuid();

        var report = _rules.CalculateOccupancy(Window, Hour, [Snapshot(floorId, From.Add(Hour), Spot(SpotStatus.Free))]);

        var sample = Assert.Single(report.Load);
        Assert.Equal(From.Add(Hour), sample.BucketStart);
    }

    /// <summary>Проверяет, что без срезов отчёт успешен и пуст.</summary>
    [Fact]
    public void NoSnapshotsGiveEmptyLoad()
    {
        var report = _rules.CalculateOccupancy(Window, Hour, []);

        Assert.Equal(AnalyticsRuleOutcome.Ok, report.Outcome);
        Assert.Empty(report.Load);
    }

    /// <summary>Проверяет, что срезы вне окна [From, To) не попадают в отчёт: окно включает начало и не включает конец.</summary>
    [Fact]
    public void SnapshotsOutsideWindowAreIgnored()
    {
        var floorId = Guid.NewGuid();
        var snapshots = new[]
        {
            Snapshot(floorId, From.Subtract(Hour), Spot(SpotStatus.Free)),
            Snapshot(floorId, From, Spot(SpotStatus.Free)),
            Snapshot(floorId, To, Spot(SpotStatus.Free))
        };

        var sample = Assert.Single(_rules.CalculateOccupancy(Window, Hour, snapshots).Load);

        Assert.Equal(From, sample.BucketStart);
    }

    /// <summary>Проверяет, что срез, начало которого не совпадает с началом интервала заданного шага, не попадает в отчёт.</summary>
    [Fact]
    public void SnapshotOffBucketGridIsIgnored()
    {
        var snapshot = Snapshot(Guid.NewGuid(), From.AddMinutes(30), Spot(SpotStatus.Free));

        Assert.Empty(_rules.CalculateOccupancy(Window, Hour, [snapshot]).Load);
    }

    /// <summary>Проверяет, что неполный последний интервал окна тоже входит в отчёт.</summary>
    [Fact]
    public void LastPartialBucketIsIncluded()
    {
        var window = new AnalyticsWindow(From, From.AddMinutes(90));
        var floorId = Guid.NewGuid();

        var report = _rules.CalculateOccupancy(window, Hour, [Snapshot(floorId, From.Add(Hour), Spot(SpotStatus.Free))]);

        var sample = Assert.Single(report.Load);
        Assert.Equal(From.Add(Hour), sample.BucketStart);
    }

    /// <summary>Проверяет, что окно и начала интервалов сравниваются как моменты времени, а не по часам в разных поясах.</summary>
    [Fact]
    public void BucketStartIsComparedAsInstant()
    {
        var startInOtherOffset = From.ToOffset(TimeSpan.FromHours(3));

        var sample = Assert.Single(
            _rules.CalculateOccupancy(Window, Hour, [Snapshot(Guid.NewGuid(), startInOtherOffset, Spot(SpotStatus.Free))]).Load);

        Assert.Equal(From, sample.BucketStart);
    }

    /// <summary>Проверяет, что шаг интервала должен быть положительным, иначе отчёт не строится.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-60)]
    public void NonPositiveBucketGivesInvalidWindow(int bucketMinutes)
    {
        var snapshot = Snapshot(Guid.NewGuid(), From, Spot(SpotStatus.Free));

        var report = _rules.CalculateOccupancy(Window, TimeSpan.FromMinutes(bucketMinutes), [snapshot]);

        Assert.Equal(AnalyticsRuleOutcome.InvalidWindow, report.Outcome);
        Assert.Empty(report.Load);
    }

    /// <summary>Проверяет, что пустое или перевёрнутое окно не даёт отчёта о занятости.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void EmptyOrReversedWindowGivesInvalidOccupancy(int lengthHours)
    {
        var window = new AnalyticsWindow(From, From.AddHours(lengthHours));

        var report = _rules.CalculateOccupancy(window, Hour, [Snapshot(Guid.NewGuid(), From, Spot(SpotStatus.Free))]);

        Assert.Equal(AnalyticsRuleOutcome.InvalidWindow, report.Outcome);
        Assert.Empty(report.Load);
    }

    /// <summary>Проверяет, что два среза для одной пары этажа и интервала — нарушение контракта входных данных.</summary>
    [Fact]
    public void DuplicateFloorBucketSnapshotIsRejected()
    {
        var floorId = Guid.NewGuid();
        var snapshots = new[] { Snapshot(floorId, From, Spot(SpotStatus.Free)), Snapshot(floorId, From) };

        Assert.Throws<ArgumentException>(() => _rules.CalculateOccupancy(Window, Hour, snapshots));
    }

    /// <summary>Проверяет, что расчёт занятости требует окно и список срезов.</summary>
    [Fact]
    public void OccupancyRequiresWindowAndSnapshots()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.CalculateOccupancy(null!, Hour, []));
        Assert.Throws<ArgumentNullException>(() => _rules.CalculateOccupancy(Window, Hour, null!));
    }

    // ---------- Запросы брони ----------

    /// <summary>Проверяет, что принятый запрос на создание брони считается успешным, в том числе бронь в виртуальную очередь.</summary>
    [Fact]
    public void AcceptedCreationsAreSucceeded()
    {
        var entries = new[] { Created(From), Created(From.AddMinutes(5)) };

        var report = _rules.CalculateRequests(Window, entries);

        Assert.Equal(AnalyticsRuleOutcome.Ok, report.Outcome);
        Assert.Equal(2, report.Succeeded);
        Assert.Equal(0, report.RefusedNoSpots);
    }

    /// <summary>Проверяет, что отказ «Мест нет» считается, включая отказ без брони.</summary>
    [Fact]
    public void NoSpotsRefusalsAreCountedIncludingRefusalWithoutBooking()
    {
        var entries = new[]
        {
            Refused(From, NoSpotsCode, withBooking: false),
            Refused(From.AddMinutes(1), NoSpotsCode, withBooking: true)
        };

        var report = _rules.CalculateRequests(Window, entries);

        Assert.Equal(0, report.Succeeded);
        Assert.Equal(2, report.RefusedNoSpots);
    }

    /// <summary>Проверяет, что отказы в создании брони по другим причинам не считаются отказами «Мест нет».</summary>
    [Theory]
    [InlineData("booking_already_active")]
    [InlineData("already_occupying")]
    public void OtherRefusalsAreNotCounted(string refusalCode)
    {
        var report = _rules.CalculateRequests(Window, [Refused(From, refusalCode, withBooking: false)]);

        Assert.Equal(AnalyticsRuleOutcome.Ok, report.Outcome);
        Assert.Equal(0, report.Succeeded);
        Assert.Equal(0, report.RefusedNoSpots);
    }

    /// <summary>
    /// Проверяет, что отмена, истечение и назначение существующей брони, а также события мест не считаются запросами брони.
    /// </summary>
    [Fact]
    public void OtherEventsAreNotRequests()
    {
        var entries = new[]
        {
            BookingEvent(HistoryActionType.BookingCancelled, From, BookingStatus.Active, BookingStatus.Cancelled),
            BookingEvent(HistoryActionType.BookingExpired, From, BookingStatus.Active, BookingStatus.Expired),
            BookingEvent(HistoryActionType.BookingAssigned, From, BookingStatus.Active, BookingStatus.Assigned),
            SpotOccupied(From)
        };

        var report = _rules.CalculateRequests(Window, entries);

        Assert.Equal(0, report.Succeeded);
        Assert.Equal(0, report.RefusedNoSpots);
    }

    /// <summary>Проверяет, что одна и та же запись истории, переданная дважды, считается один раз.</summary>
    [Fact]
    public void DuplicateEntriesAreCountedOnce()
    {
        var created = Created(From);
        var refused = Refused(From, NoSpotsCode, withBooking: false);

        var report = _rules.CalculateRequests(Window, [created, refused, created, refused]);

        Assert.Equal(1, report.Succeeded);
        Assert.Equal(1, report.RefusedNoSpots);
    }

    /// <summary>Проверяет, что записи вне окна [From, To) не считаются: начало включено, конец — нет.</summary>
    [Fact]
    public void EntriesOutsideWindowAreIgnored()
    {
        var entries = new[]
        {
            Created(From.AddTicks(-1)),
            Created(From),
            Created(To.AddTicks(-1)),
            Created(To),
            Refused(To, NoSpotsCode, withBooking: false)
        };

        var report = _rules.CalculateRequests(Window, entries);

        Assert.Equal(2, report.Succeeded);
        Assert.Equal(0, report.RefusedNoSpots);
    }

    /// <summary>Проверяет, что без записей оба счётчика заданы нулём.</summary>
    [Fact]
    public void NoEntriesGiveZeroCounters()
    {
        var report = _rules.CalculateRequests(Window, []);

        Assert.Equal(AnalyticsRuleOutcome.Ok, report.Outcome);
        Assert.Equal(0, report.Succeeded);
        Assert.Equal(0, report.RefusedNoSpots);
    }

    /// <summary>Проверяет, что пустое или перевёрнутое окно не даёт отчёта о запросах.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void EmptyOrReversedWindowGivesInvalidRequests(int lengthHours)
    {
        var window = new AnalyticsWindow(From, From.AddHours(lengthHours));

        var report = _rules.CalculateRequests(window, [Created(From)]);

        Assert.Equal(AnalyticsRuleOutcome.InvalidWindow, report.Outcome);
        Assert.Equal(0, report.Succeeded);
        Assert.Equal(0, report.RefusedNoSpots);
    }

    /// <summary>Проверяет, что расчёт запросов требует окно и список записей.</summary>
    [Fact]
    public void RequestsRequireWindowAndEntries()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.CalculateRequests(null!, []));
        Assert.Throws<ArgumentNullException>(() => _rules.CalculateRequests(Window, null!));
    }

    // ---------- Помощники ----------

    /// <summary>Код отказа «Мест нет» в деталях истории брони; совпадает с кодом ошибки API (решение пользователя 2026-12-08).</summary>
    private const string NoSpotsCode = "no_spots";

    private static SpotLoadFacts Spot(SpotStatus status, bool isActive = true) => new(Guid.NewGuid(), status, isActive);

    private static FloorOccupancySnapshot Snapshot(Guid floorId, DateTimeOffset bucketStart, params SpotLoadFacts[] spots) =>
        new(floorId, bucketStart, spots);

    /// <summary>Два идентификатора этажей в порядке, в котором отчёт обязан их выдать.</summary>
    private static (Guid First, Guid Second) OrderedFloorIds()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        return a.CompareTo(b) < 0 ? (a, b) : (b, a);
    }

    private static void AssertSample(FloorLoadSample sample, Guid floorId, DateTimeOffset bucketStart, int occupied, int available)
    {
        Assert.Equal(floorId, sample.FloorId);
        Assert.Equal(bucketStart, sample.BucketStart);
        Assert.Equal(occupied, sample.Occupied);
        Assert.Equal(available, sample.Available);
    }

    /// <summary>Принятое создание брони.</summary>
    private static HistoryEntry Created(DateTimeOffset at)
    {
        var id = Guid.NewGuid();
        return new HistoryEntry(
            id, TestSpots.ParkingId, HistoryActionType.BookingCreated, HistoryStatus.Succeeded, at, Guid.NewGuid(),
            bookingDetails: new BookingHistoryDetails(id, Guid.NewGuid(), newStatus: BookingStatus.Active));
    }

    /// <summary>Отклонённый запрос на создание брони с кодом отказа; брони после отказа может не быть.</summary>
    private static HistoryEntry Refused(DateTimeOffset at, string refusalCode, bool withBooking)
    {
        var id = Guid.NewGuid();
        return new HistoryEntry(
            id, TestSpots.ParkingId, HistoryActionType.BookingCreated, HistoryStatus.Rejected, at, Guid.NewGuid(),
            bookingDetails: new BookingHistoryDetails(
                id, withBooking ? Guid.NewGuid() : null, refusalReasonCode: refusalCode));
    }

    /// <summary>Событие существующей брони со сменой статуса.</summary>
    private static HistoryEntry BookingEvent(
        HistoryActionType action, DateTimeOffset at, BookingStatus previous, BookingStatus current)
    {
        var id = Guid.NewGuid();
        return new HistoryEntry(
            id, TestSpots.ParkingId, action, HistoryStatus.Succeeded, at, Guid.NewGuid(),
            bookingDetails: new BookingHistoryDetails(id, Guid.NewGuid(), previous, current, refusalReasonCode: NoSpotsCode));
    }

    /// <summary>Занятие места через «Занял».</summary>
    private static HistoryEntry SpotOccupied(DateTimeOffset at)
    {
        var id = Guid.NewGuid();
        return new HistoryEntry(
            id, TestSpots.ParkingId, HistoryActionType.SpotOccupied, HistoryStatus.Succeeded, at, Guid.NewGuid(),
            occupancyDetails: new OccupancyEventHistoryDetails(id, Guid.NewGuid(), SpotStatus.Free, SpotStatus.Occupied));
    }
}
