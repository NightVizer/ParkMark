using ParkMark.BusinessLogic.History;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.History;

/// <summary>Проверяет решение о записи события в историю через контракт <see cref="IHistoryRecordRules"/>.</summary>
public sealed class HistoryRecordRulesTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 7, 9, 41, 0, TimeSpan.FromHours(3));

    private readonly IHistoryRecordRules _rules = BusinessLogicServices.Get<IHistoryRecordRules>();

    /// <summary>Проверяет, что успешное создание брони записывается, а решение несёт запись и парковку.</summary>
    [Fact]
    public void SucceededBookingCreationIsRecorded()
    {
        var entryId = Guid.NewGuid();
        var parkingId = Guid.NewGuid();
        var facts = BookingFacts(entryId, parkingId, HistoryActionType.BookingCreated, HistoryStatus.Succeeded,
            new BookingHistoryDetails(entryId, Guid.NewGuid(), newStatus: BookingStatus.Active));

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.Record, decision.Outcome);
        Assert.Equal(entryId, decision.EntryId);
        Assert.Equal(parkingId, decision.ParkingId);
    }

    /// <summary>Проверяет, что отказ без брони записывается с кодом отказа и сохраняет парковку.</summary>
    [Fact]
    public void RefusalWithoutBookingIsRecordedWithParking()
    {
        var entryId = Guid.NewGuid();
        var parkingId = Guid.NewGuid();
        var facts = BookingFacts(entryId, parkingId, HistoryActionType.BookingCreated, HistoryStatus.Rejected,
            new BookingHistoryDetails(entryId, bookingId: null, refusalReasonCode: "NoSpots"));

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.Record, decision.Outcome);
        Assert.Equal(entryId, decision.EntryId);
        Assert.Equal(parkingId, decision.ParkingId);
    }

    /// <summary>Проверяет, что отклонённый запрос брони без кода отказа не записывается, но решение сохраняет парковку.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectedBookingCreationWithoutRefusalCodeIsInvalid(string? refusalCode)
    {
        var entryId = Guid.NewGuid();
        var parkingId = Guid.NewGuid();
        var facts = BookingFacts(entryId, parkingId, HistoryActionType.BookingCreated, HistoryStatus.Rejected,
            new BookingHistoryDetails(entryId, refusalReasonCode: refusalCode));

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.InvalidFacts, decision.Outcome);
        Assert.Null(decision.EntryId);
        Assert.Equal(parkingId, decision.ParkingId);
    }

    /// <summary>
    /// Проверяет, что каждое действие истории значимо при любом исходе, если детали подходят к действию.
    /// Пары «действие — вид деталей» взяты из инвариантов записи истории в модели.
    /// </summary>
    [Theory]
    [MemberData(nameof(ActionsWithAllowedDetailKinds))]
    public void EveryActionWithAllowedDetailsIsRecordedForEveryStatus(HistoryActionType action, HistoryDetailKind kind)
    {
        foreach (var status in Enum.GetValues<HistoryStatus>())
        {
            var parkingId = Guid.NewGuid();
            var facts = ValidFacts(action, kind, status, parkingId);

            var decision = _rules.Record(facts);

            Assert.Equal(HistoryRecordOutcome.Record, decision.Outcome);
            Assert.Equal(facts.EntryId, decision.EntryId);
            Assert.Equal(parkingId, decision.ParkingId);
        }
    }

    /// <summary>Проверяет, что детали, не подходящие к действию, дают «факты не согласованы».</summary>
    [Theory]
    [InlineData(HistoryActionType.BookingCreated, HistoryDetailKind.OccupancyEvent)]
    [InlineData(HistoryActionType.BookingCompleted, HistoryDetailKind.AdminAction)]
    [InlineData(HistoryActionType.SpotOccupied, HistoryDetailKind.Booking)]
    [InlineData(HistoryActionType.SpotReleased, HistoryDetailKind.Booking)]
    [InlineData(HistoryActionType.NightQuestioned, HistoryDetailKind.AdminAction)]
    [InlineData(HistoryActionType.OfflineConflictDetected, HistoryDetailKind.Booking)]
    [InlineData(HistoryActionType.AdminCorrection, HistoryDetailKind.OccupancyEvent)]
    public void DetailsNotMatchingActionAreInvalid(HistoryActionType action, HistoryDetailKind kind)
    {
        var parkingId = Guid.NewGuid();
        var facts = ValidFacts(action, kind, HistoryStatus.Succeeded, parkingId);

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.InvalidFacts, decision.Outcome);
        Assert.Null(decision.EntryId);
        Assert.Equal(parkingId, decision.ParkingId);
    }

    /// <summary>Проверяет, что переданные детали должны соответствовать заявленному виду деталей.</summary>
    [Fact]
    public void DetailsOfOtherKindThanDeclaredAreInvalid()
    {
        var entryId = Guid.NewGuid();
        var facts = new HistoryFacts(entryId, Guid.NewGuid(), "spot-occupied:1", HistoryActionType.SpotOccupied,
            HistoryStatus.Succeeded, At, Guid.NewGuid(), HistoryDetailKind.AdminAction,
            occupancy: new OccupancyEventHistoryDetails(entryId, Guid.NewGuid(), SpotStatus.Free, SpotStatus.Occupied));

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.InvalidFacts, decision.Outcome);
    }

    /// <summary>Проверяет, что событие без деталей не записывается.</summary>
    [Fact]
    public void FactsWithoutDetailsAreInvalid()
    {
        var facts = new HistoryFacts(Guid.NewGuid(), Guid.NewGuid(), "booking-created:1", HistoryActionType.BookingCreated,
            HistoryStatus.Succeeded, At, Guid.NewGuid(), HistoryDetailKind.Booking);

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.InvalidFacts, decision.Outcome);
    }

    /// <summary>Проверяет, что событие с двумя наборами деталей не записывается, даже если один из них подходит.</summary>
    [Fact]
    public void FactsWithTwoDetailSetsAreInvalid()
    {
        var entryId = Guid.NewGuid();
        var spotId = Guid.NewGuid();
        var facts = new HistoryFacts(entryId, Guid.NewGuid(), "spot-released:1", HistoryActionType.SpotReleased,
            HistoryStatus.Succeeded, At, Guid.NewGuid(), HistoryDetailKind.OccupancyEvent,
            occupancy: new OccupancyEventHistoryDetails(entryId, spotId, SpotStatus.Occupied, SpotStatus.Free),
            admin: new AdminActionHistoryDetails(entryId, spotId, SpotStatus.Occupied, SpotStatus.Free, reason: "Ошибка"));

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.InvalidFacts, decision.Outcome);
    }

    /// <summary>Проверяет, что детали другой записи истории не записываются под этой записью.</summary>
    [Theory]
    [InlineData(HistoryDetailKind.Booking)]
    [InlineData(HistoryDetailKind.OccupancyEvent)]
    [InlineData(HistoryDetailKind.AdminAction)]
    public void DetailsOfOtherEntryAreInvalid(HistoryDetailKind kind)
    {
        var otherEntryId = Guid.NewGuid();
        var spotId = Guid.NewGuid();
        var action = kind switch
        {
            HistoryDetailKind.Booking => HistoryActionType.BookingCancelled,
            HistoryDetailKind.OccupancyEvent => HistoryActionType.SpotOccupied,
            _ => HistoryActionType.AdminCorrection
        };
        var facts = new HistoryFacts(Guid.NewGuid(), Guid.NewGuid(), "event:1", action, HistoryStatus.Succeeded, At,
            Guid.NewGuid(), kind,
            booking: kind == HistoryDetailKind.Booking
                ? new BookingHistoryDetails(otherEntryId, Guid.NewGuid(), BookingStatus.Active, BookingStatus.Cancelled)
                : null,
            occupancy: kind == HistoryDetailKind.OccupancyEvent
                ? new OccupancyEventHistoryDetails(otherEntryId, spotId, SpotStatus.Free, SpotStatus.Occupied)
                : null,
            admin: kind == HistoryDetailKind.AdminAction
                ? new AdminActionHistoryDetails(otherEntryId, spotId, SpotStatus.Free, SpotStatus.Unavailable, reason: "Ремонт")
                : null);

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.InvalidFacts, decision.Outcome);
    }

    /// <summary>Проверяет, что разрешение конфликта без ссылки на запись о конфликте не записывается.</summary>
    [Fact]
    public void ConflictResolutionWithoutLinkIsInvalid()
    {
        var entryId = Guid.NewGuid();
        var facts = new HistoryFacts(entryId, Guid.NewGuid(), "conflict-closed:1", HistoryActionType.OfflineConflictResolved,
            HistoryStatus.Succeeded, At, Guid.NewGuid(), HistoryDetailKind.OccupancyEvent,
            occupancy: new OccupancyEventHistoryDetails(entryId, Guid.NewGuid(), SpotStatus.Occupied, SpotStatus.Free,
                occupancyEventId: Guid.NewGuid()));

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.InvalidFacts, decision.Outcome);
    }

    /// <summary>
    /// Проверяет, что разрешение конфликта с деталями действия администратора не записывается:
    /// ссылка на конфликт есть только в деталях офлайн-события (решение пользователя 2026-12-07).
    /// </summary>
    [Fact]
    public void ConflictResolutionWithAdminDetailsIsInvalid()
    {
        var entryId = Guid.NewGuid();
        var facts = new HistoryFacts(entryId, Guid.NewGuid(), "conflict-closed:1", HistoryActionType.OfflineConflictResolved,
            HistoryStatus.Succeeded, At, Guid.NewGuid(), HistoryDetailKind.AdminAction,
            admin: new AdminActionHistoryDetails(entryId, Guid.NewGuid(), SpotStatus.Occupied, SpotStatus.Free,
                reason: "Сотрудник уехал"));

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.InvalidFacts, decision.Outcome);
    }

    /// <summary>Проверяет, что ссылка на запись о конфликте допустима только в разрешении конфликта.</summary>
    [Theory]
    [InlineData(HistoryActionType.SpotOccupied)]
    [InlineData(HistoryActionType.SpotReleased)]
    [InlineData(HistoryActionType.NightQuestioned)]
    [InlineData(HistoryActionType.NightConfirmed)]
    [InlineData(HistoryActionType.OfflineConflictDetected)]
    public void ConflictLinkOutsideResolutionIsInvalid(HistoryActionType action)
    {
        var entryId = Guid.NewGuid();
        var facts = new HistoryFacts(entryId, Guid.NewGuid(), "event:1", action, HistoryStatus.Succeeded, At,
            Guid.NewGuid(), HistoryDetailKind.OccupancyEvent,
            occupancy: new OccupancyEventHistoryDetails(entryId, Guid.NewGuid(), SpotStatus.Free, SpotStatus.Occupied,
                resolvesHistoryId: Guid.NewGuid()));

        var decision = _rules.Record(facts);

        Assert.Equal(HistoryRecordOutcome.InvalidFacts, decision.Outcome);
    }

    /// <summary>Проверяет, что без фактов решение не принимается.</summary>
    [Fact]
    public void RecordRequiresFacts()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.Record(null!));
    }

    /// <summary>Пары «действие — допустимый вид деталей» из инвариантов <see cref="HistoryEntry"/>, кроме разрешения конфликта с деталями администратора.</summary>
    public static TheoryData<HistoryActionType, HistoryDetailKind> ActionsWithAllowedDetailKinds() => new()
    {
        { HistoryActionType.BookingCreated, HistoryDetailKind.Booking },
        { HistoryActionType.BookingExtensionOffered, HistoryDetailKind.Booking },
        { HistoryActionType.BookingExtended, HistoryDetailKind.Booking },
        { HistoryActionType.BookingAssigned, HistoryDetailKind.Booking },
        { HistoryActionType.BookingCancelled, HistoryDetailKind.Booking },
        { HistoryActionType.BookingExpired, HistoryDetailKind.Booking },
        { HistoryActionType.BookingCompleted, HistoryDetailKind.Booking },
        { HistoryActionType.SpotOccupied, HistoryDetailKind.OccupancyEvent },
        { HistoryActionType.SpotOccupied, HistoryDetailKind.AdminAction },
        { HistoryActionType.SpotReleased, HistoryDetailKind.OccupancyEvent },
        { HistoryActionType.SpotReleased, HistoryDetailKind.AdminAction },
        { HistoryActionType.NightQuestioned, HistoryDetailKind.OccupancyEvent },
        { HistoryActionType.NightConfirmed, HistoryDetailKind.OccupancyEvent },
        { HistoryActionType.OfflineConflictDetected, HistoryDetailKind.OccupancyEvent },
        { HistoryActionType.OfflineConflictResolved, HistoryDetailKind.OccupancyEvent },
        { HistoryActionType.AdminCorrection, HistoryDetailKind.AdminAction }
    };

    /// <summary>
    /// Собирает факты с одним набором деталей указанного вида: код отказа — для отклонённого создания брони,
    /// ссылка на конфликт — для его разрешения.
    /// </summary>
    private static HistoryFacts ValidFacts(HistoryActionType action, HistoryDetailKind kind, HistoryStatus status, Guid parkingId)
    {
        var entryId = Guid.NewGuid();
        var spotId = Guid.NewGuid();
        var refusalCode = action == HistoryActionType.BookingCreated && status == HistoryStatus.Rejected ? "NoSpots" : null;
        var resolvesHistoryId = action == HistoryActionType.OfflineConflictResolved ? Guid.NewGuid() : (Guid?)null;

        return new HistoryFacts(entryId, parkingId, $"{action}:{entryId}", action, status, At, Guid.NewGuid(), kind,
            booking: kind == HistoryDetailKind.Booking
                ? new BookingHistoryDetails(entryId, Guid.NewGuid(), refusalReasonCode: refusalCode)
                : null,
            occupancy: kind == HistoryDetailKind.OccupancyEvent
                ? new OccupancyEventHistoryDetails(entryId, spotId, SpotStatus.Free, SpotStatus.Occupied,
                    occupancyEventId: Guid.NewGuid(), resolvesHistoryId: resolvesHistoryId)
                : null,
            admin: kind == HistoryDetailKind.AdminAction
                ? new AdminActionHistoryDetails(entryId, spotId, SpotStatus.Occupied, SpotStatus.Free,
                    affectedUserId: Guid.NewGuid(), reason: "Ошибочная отметка")
                : null);
    }

    /// <summary>Собирает факты события брони с переданными деталями.</summary>
    private static HistoryFacts BookingFacts(Guid entryId, Guid parkingId, HistoryActionType action, HistoryStatus status,
        BookingHistoryDetails details)
    {
        return new HistoryFacts(entryId, parkingId, $"{action}:{entryId}", action, status, At, Guid.NewGuid(),
            HistoryDetailKind.Booking, booking: details);
    }
}
