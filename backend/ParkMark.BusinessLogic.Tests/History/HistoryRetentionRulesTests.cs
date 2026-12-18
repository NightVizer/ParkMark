using ParkMark.BusinessLogic.History;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.History;

/// <summary>Проверяет обезличивание записи истории после срока хранения через контракт <see cref="IHistoryRetentionRules"/>.</summary>
public sealed class HistoryRetentionRulesTests
{
    private static readonly DateTimeOffset CreatedAt = new(2020, 3, 1, 10, 0, 0, TimeSpan.FromHours(3));

    /// <summary>Парковка, к которой относятся записи теста.</summary>
    private static readonly Guid ParkingId = Guid.NewGuid();

    /// <summary>Пять лет после <see cref="CreatedAt"/>: момент, когда срок хранения истёк.</summary>
    private static readonly DateTimeOffset RetentionEnd = new(2025, 3, 1, 10, 0, 0, TimeSpan.FromHours(3));

    private readonly IHistoryRetentionRules _rules = BusinessLogicServices.Get<IHistoryRetentionRules>();

    /// <summary>Проверяет, что до истечения срока хранения запись остаётся без изменений.</summary>
    [Fact]
    public void EntryBeforeRetentionEndIsNotDue()
    {
        var entry = BookingEntry();

        var decision = _rules.Anonymize(entry, RetentionEnd.AddSeconds(-1));

        Assert.Equal(AnonymizationOutcome.NotDue, decision.Outcome);
        Assert.Equal(entry.Id, decision.EntryId);
        Assert.Null(decision.AnonymizedEntry);
    }

    /// <summary>Проверяет, что свежая запись не обезличивается.</summary>
    [Fact]
    public void FreshEntryIsNotDue()
    {
        var entry = BookingEntry();

        var decision = _rules.Anonymize(entry, CreatedAt.AddDays(1));

        Assert.Equal(AnonymizationOutcome.NotDue, decision.Outcome);
        Assert.Null(decision.AnonymizedEntry);
    }

    /// <summary>Проверяет, что в момент истечения срока хранения запись обезличивается.</summary>
    [Fact]
    public void EntryAtRetentionEndIsAnonymized()
    {
        var entry = BookingEntry();

        var decision = _rules.Anonymize(entry, RetentionEnd);

        Assert.Equal(AnonymizationOutcome.Anonymize, decision.Outcome);
        Assert.Equal(entry.Id, decision.EntryId);
        Assert.NotNull(decision.AnonymizedEntry);
    }

    /// <summary>Проверяет, что срок сравнивается по моменту времени, а не по часам в разных часовых поясах.</summary>
    [Fact]
    public void RetentionEndIsComparedAsInstant()
    {
        var entry = BookingEntry();
        var oneSecondBeforeInUtc = new DateTimeOffset(2025, 3, 1, 6, 59, 59, TimeSpan.Zero);
        var exactlyInUtc = new DateTimeOffset(2025, 3, 1, 7, 0, 0, TimeSpan.Zero);

        Assert.Equal(AnonymizationOutcome.NotDue, _rules.Anonymize(entry, oneSecondBeforeInUtc).Outcome);
        Assert.Equal(AnonymizationOutcome.Anonymize, _rules.Anonymize(entry, exactlyInUtc).Outcome);
    }

    /// <summary>
    /// Проверяет обезличивание события брони: убираются инициатор и бронь,
    /// остаются ID записи, действие, исход, время, статусы и код отказа.
    /// </summary>
    [Fact]
    public void BookingEntryLosesInitiatorAndBookingButKeepsFacts()
    {
        var entry = BookingEntry();

        var anonymized = _rules.Anonymize(entry, RetentionEnd.AddYears(1)).AnonymizedEntry!;

        Assert.Equal(entry.Id, anonymized.Id);
        Assert.Equal(HistoryActionType.BookingCancelled, anonymized.ActionType);
        Assert.Equal(HistoryStatus.Succeeded, anonymized.Status);
        Assert.Equal(CreatedAt, anonymized.CreatedAt);
        Assert.Equal(HistoryDetailKind.Booking, anonymized.DetailKind);
        Assert.Null(anonymized.InitiatorUserId);
        var details = Assert.IsType<BookingHistoryDetails>(anonymized.BookingDetails);
        Assert.Equal(entry.Id, details.HistoryId);
        Assert.Null(details.BookingId);
        Assert.Equal(BookingStatus.Active, details.PreviousStatus);
        Assert.Equal(BookingStatus.Cancelled, details.NewStatus);
        Assert.Equal("NoSpots", details.RefusalReasonCode);
        Assert.Null(anonymized.OccupancyDetails);
        Assert.Null(anonymized.AdminDetails);
    }

    /// <summary>
    /// Проверяет обезличивание офлайн-события: убираются инициатор и ссылка на событие занятия,
    /// остаются место, статусы места и ссылка на запись о конфликте.
    /// </summary>
    [Fact]
    public void OccupancyEntryLosesInitiatorAndEventButKeepsSpotAndConflictLink()
    {
        var entryId = Guid.NewGuid();
        var spotId = Guid.NewGuid();
        var conflictEntryId = Guid.NewGuid();
        var entry = new HistoryEntry(entryId, ParkingId, HistoryActionType.OfflineConflictResolved, HistoryStatus.Succeeded, CreatedAt,
            Guid.NewGuid(), occupancyDetails: new OccupancyEventHistoryDetails(entryId, spotId, SpotStatus.Occupied,
                SpotStatus.Free, occupancyEventId: Guid.NewGuid(), resolvesHistoryId: conflictEntryId));

        var anonymized = _rules.Anonymize(entry, RetentionEnd).AnonymizedEntry!;

        Assert.Equal(entryId, anonymized.Id);
        Assert.Equal(HistoryActionType.OfflineConflictResolved, anonymized.ActionType);
        Assert.Null(anonymized.InitiatorUserId);
        var details = Assert.IsType<OccupancyEventHistoryDetails>(anonymized.OccupancyDetails);
        Assert.Null(details.OccupancyEventId);
        Assert.Equal(spotId, details.SpotId);
        Assert.Equal(SpotStatus.Occupied, details.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Free, details.NewSpotStatus);
        Assert.Equal(conflictEntryId, details.ResolvesHistoryId);
    }

    /// <summary>
    /// Проверяет обезличивание действия администратора: убираются инициатор, затронутый пользователь
    /// и текст причины, остаются место, статусы места и вид действия.
    /// </summary>
    [Fact]
    public void AdminEntryLosesPeopleAndReasonButKeepsSpot()
    {
        var entryId = Guid.NewGuid();
        var spotId = Guid.NewGuid();
        var entry = new HistoryEntry(entryId, ParkingId, HistoryActionType.AdminCorrection, HistoryStatus.Succeeded, CreatedAt,
            Guid.NewGuid(), adminDetails: new AdminActionHistoryDetails(entryId, spotId, SpotStatus.Occupied,
                SpotStatus.Free, affectedUserId: Guid.NewGuid(), reason: "Иванов уехал в 18:00",
                actionKind: AdminActionKind.ReleaseWithoutAsking));

        var anonymized = _rules.Anonymize(entry, RetentionEnd).AnonymizedEntry!;

        Assert.Equal(entryId, anonymized.Id);
        Assert.Equal(HistoryActionType.AdminCorrection, anonymized.ActionType);
        Assert.Equal(HistoryStatus.Succeeded, anonymized.Status);
        Assert.Equal(CreatedAt, anonymized.CreatedAt);
        Assert.Null(anonymized.InitiatorUserId);
        var details = Assert.IsType<AdminActionHistoryDetails>(anonymized.AdminDetails);
        Assert.Null(details.AffectedUserId);
        Assert.Null(details.Reason);
        Assert.Equal(spotId, details.SpotId);
        Assert.Equal(SpotStatus.Occupied, details.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Free, details.NewSpotStatus);
        Assert.Equal(AdminActionKind.ReleaseWithoutAsking, details.ActionKind);
    }

    /// <summary>Проверяет, что обезличенная запись остаётся записью той же парковки: парковка личность не раскрывает.</summary>
    [Fact]
    public void AnonymizedEntryKeepsParking()
    {
        var anonymized = _rules.Anonymize(BookingEntry(), RetentionEnd).AnonymizedEntry!;

        Assert.Equal(ParkingId, anonymized.ParkingId);
    }

    /// <summary>Проверяет, что обезличивание строит новую запись и не меняет переданную.</summary>
    [Fact]
    public void AnonymizationDoesNotChangeOriginalEntry()
    {
        var initiatorId = Guid.NewGuid();
        var bookingId = Guid.NewGuid();
        var entry = BookingEntry(initiatorId, bookingId);

        var anonymized = _rules.Anonymize(entry, RetentionEnd).AnonymizedEntry;

        Assert.NotSame(entry, anonymized);
        Assert.Equal(initiatorId, entry.InitiatorUserId);
        Assert.Equal(bookingId, entry.BookingDetails!.BookingId);
    }

    /// <summary>Проверяет, что без записи решение не принимается.</summary>
    [Fact]
    public void AnonymizeRequiresEntry()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.Anonymize(null!, RetentionEnd));
    }

    /// <summary>
    /// Проверяет границу обезличивания: запись, созданная не позже границы, к этому моменту обезличивается, созданная
    /// позже — нет. По границе координация не ищет обезличенные записи по личности.
    /// </summary>
    [Fact]
    public void AnonymizedUpToSplitsAnonymizedFromKeptEntries()
    {
        var boundary = _rules.AnonymizedUpTo(RetentionEnd);

        Assert.Equal(CreatedAt, boundary);
        Assert.Equal(AnonymizationOutcome.Anonymize, _rules.Anonymize(BookingEntry(at: boundary), RetentionEnd).Outcome);
        Assert.Equal(AnonymizationOutcome.NotDue,
            _rules.Anonymize(BookingEntry(at: boundary.AddTicks(1)), RetentionEnd).Outcome);
    }

    /// <summary>
    /// Проверяет, что запись 29 февраля обезличивается по той же границе, что видит поиск: пока граница раньше записи,
    /// запись не обезличена.
    /// </summary>
    [Fact]
    public void LeapDayEntryFollowsAnonymizedUpTo()
    {
        var leapDay = new DateTimeOffset(2024, 2, 29, 12, 0, 0, TimeSpan.Zero);
        var entry = BookingEntry(at: leapDay);
        var fiveYearsLater = new DateTimeOffset(2029, 2, 28, 12, 0, 0, TimeSpan.Zero);
        var dayAfter = fiveYearsLater.AddDays(1);

        Assert.True(_rules.AnonymizedUpTo(fiveYearsLater) < leapDay);
        Assert.Equal(AnonymizationOutcome.NotDue, _rules.Anonymize(entry, fiveYearsLater).Outcome);
        Assert.True(_rules.AnonymizedUpTo(dayAfter) >= leapDay);
        Assert.Equal(AnonymizationOutcome.Anonymize, _rules.Anonymize(entry, dayAfter).Outcome);
    }

    /// <summary>Создаёт запись об отмене брони с причиной «Мест нет», по умолчанию — в <see cref="CreatedAt"/>.</summary>
    private static HistoryEntry BookingEntry(Guid? initiatorId = null, Guid? bookingId = null, DateTimeOffset? at = null)
    {
        var entryId = Guid.NewGuid();
        return new HistoryEntry(entryId, ParkingId, HistoryActionType.BookingCancelled, HistoryStatus.Succeeded, at ?? CreatedAt,
            initiatorId ?? Guid.NewGuid(), bookingDetails: new BookingHistoryDetails(entryId, bookingId ?? Guid.NewGuid(),
                BookingStatus.Active, BookingStatus.Cancelled, refusalReasonCode: "NoSpots"));
    }
}
