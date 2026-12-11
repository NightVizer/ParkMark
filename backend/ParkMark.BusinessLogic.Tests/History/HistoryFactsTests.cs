using ParkMark.BusinessLogic.History;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.History;

/// <summary>Проверяет входные данные <see cref="HistoryFacts"/>, которые координация передаёт правилу записи истории.</summary>
public sealed class HistoryFactsTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 7, 9, 41, 0, TimeSpan.FromHours(3));

    /// <summary>Проверяет, что факты сохраняют переданные значения без изменений.</summary>
    [Fact]
    public void FactsKeepPassedValues()
    {
        var entryId = Guid.NewGuid();
        var parkingId = Guid.NewGuid();
        var initiatorId = Guid.NewGuid();
        var details = new BookingHistoryDetails(entryId, refusalReasonCode: "NoSpots");

        var facts = new HistoryFacts(entryId, parkingId, "booking-request:42", HistoryActionType.BookingCreated,
            HistoryStatus.Rejected, At, initiatorId, HistoryDetailKind.Booking, booking: details);

        Assert.Equal(entryId, facts.EntryId);
        Assert.Equal(parkingId, facts.ParkingId);
        Assert.Equal("booking-request:42", facts.EventKey);
        Assert.Equal(HistoryActionType.BookingCreated, facts.Action);
        Assert.Equal(HistoryStatus.Rejected, facts.Status);
        Assert.Equal(At, facts.At);
        Assert.Equal(initiatorId, facts.InitiatorId);
        Assert.Equal(HistoryDetailKind.Booking, facts.DetailKind);
        Assert.Same(details, facts.Booking);
        Assert.Null(facts.Occupancy);
        Assert.Null(facts.Admin);
    }

    /// <summary>Проверяет, что событие системы без инициатора допустимо.</summary>
    [Fact]
    public void FactsAllowSystemEventWithoutInitiator()
    {
        var entryId = Guid.NewGuid();

        var facts = new HistoryFacts(entryId, Guid.NewGuid(), "deadline:1", HistoryActionType.BookingExpired,
            HistoryStatus.Succeeded, At, initiatorId: null, HistoryDetailKind.Booking,
            booking: new BookingHistoryDetails(entryId, Guid.NewGuid(), BookingStatus.ExtensionOffered, BookingStatus.Expired));

        Assert.Null(facts.InitiatorId);
    }

    /// <summary>Проверяет, что без идентификатора записи факты не создаются.</summary>
    [Fact]
    public void FactsRequireEntryId()
    {
        Assert.Throws<ArgumentException>(() => new HistoryFacts(Guid.Empty, Guid.NewGuid(), "event:1",
            HistoryActionType.BookingCreated, HistoryStatus.Succeeded, At, null, HistoryDetailKind.Booking));
    }

    /// <summary>Проверяет, что без парковки факты не создаются: парковка нужна для всех исходов.</summary>
    [Fact]
    public void FactsRequireParkingId()
    {
        Assert.Throws<ArgumentException>(() => new HistoryFacts(Guid.NewGuid(), Guid.Empty, "event:1",
            HistoryActionType.BookingCreated, HistoryStatus.Rejected, At, null, HistoryDetailKind.Booking));
    }

    /// <summary>Проверяет, что без ключа события факты не создаются.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FactsRequireEventKey(string? eventKey)
    {
        Assert.ThrowsAny<ArgumentException>(() => new HistoryFacts(Guid.NewGuid(), Guid.NewGuid(), eventKey!,
            HistoryActionType.BookingCreated, HistoryStatus.Succeeded, At, null, HistoryDetailKind.Booking));
    }

    /// <summary>Проверяет, что пустой идентификатор инициатора не принимается вместо его отсутствия.</summary>
    [Fact]
    public void FactsRejectEmptyInitiatorId()
    {
        Assert.Throws<ArgumentException>(() => new HistoryFacts(Guid.NewGuid(), Guid.NewGuid(), "event:1",
            HistoryActionType.BookingCreated, HistoryStatus.Succeeded, At, Guid.Empty, HistoryDetailKind.Booking));
    }

    /// <summary>Проверяет, что неизвестные значения действия, исхода и вида деталей не принимаются.</summary>
    [Fact]
    public void FactsRejectUndefinedEnumValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HistoryFacts(Guid.NewGuid(), Guid.NewGuid(), "event:1",
            (HistoryActionType)999, HistoryStatus.Succeeded, At, null, HistoryDetailKind.Booking));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HistoryFacts(Guid.NewGuid(), Guid.NewGuid(), "event:1",
            HistoryActionType.BookingCreated, (HistoryStatus)999, At, null, HistoryDetailKind.Booking));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HistoryFacts(Guid.NewGuid(), Guid.NewGuid(), "event:1",
            HistoryActionType.BookingCreated, HistoryStatus.Succeeded, At, null, (HistoryDetailKind)999));
    }
}
