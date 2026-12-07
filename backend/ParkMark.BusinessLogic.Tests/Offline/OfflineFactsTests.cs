using ParkMark.BusinessLogic.Offline;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Offline;

/// <summary>Проверяет входные данные офлайн-модуля: факты о конфликте и применённое исправление места.</summary>
public sealed class OfflineFactsTests
{
    /// <summary>Проверяет, что факты о конфликте сохраняют событие, парковку, запись истории, день и открытость.</summary>
    [Fact]
    public void ConflictFactsKeepWhatCoordinationPassed()
    {
        var action = TestOffline.Event(Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Occupy);
        action.RecordFirstResult(SyncResult.Conflict, TestOffline.ReceivedAt);
        var parkingId = Guid.NewGuid();
        var historyId = Guid.NewGuid();

        var facts = new OfflineConflictFacts(action, parkingId, historyId, TestOffline.Today, isOpen: true);

        Assert.Same(action, facts.Action);
        Assert.Equal(parkingId, facts.ParkingId);
        Assert.Equal(historyId, facts.ConflictHistoryId);
        Assert.Equal(TestOffline.Today, facts.RegisteredDay);
        Assert.True(facts.IsOpen);
    }

    /// <summary>
    /// Проверяет, что конфликт строится только по офлайн-событию с первым результатом «конфликт», с парковкой и
    /// записью истории.
    /// </summary>
    [Fact]
    public void ConflictFactsRequireOfflineConflictEventParkingAndHistory()
    {
        var noResult = TestOffline.Event(Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Occupy);
        var accepted = TestOffline.Event(Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Occupy);
        accepted.RecordFirstResult(SyncResult.Accepted, TestOffline.ReceivedAt);
        var online = new OccupancyEvent(
            Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Occupy, OccupancySource.Online, Guid.NewGuid(),
            TestOffline.DeviceAt, TestOffline.ReceivedAt);
        online.RecordFirstResult(SyncResult.Conflict, TestOffline.ReceivedAt);
        var conflict = TestOffline.Event(Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Occupy);
        conflict.RecordFirstResult(SyncResult.Conflict, TestOffline.ReceivedAt);

        Assert.Throws<ArgumentNullException>(
            () => new OfflineConflictFacts(null!, Guid.NewGuid(), Guid.NewGuid(), TestOffline.Today, true));
        foreach (var action in new[] { noResult, accepted, online })
            Assert.Throws<ArgumentException>(
                () => new OfflineConflictFacts(action, Guid.NewGuid(), Guid.NewGuid(), TestOffline.Today, true));
        Assert.Throws<ArgumentException>(
            () => new OfflineConflictFacts(conflict, Guid.Empty, Guid.NewGuid(), TestOffline.Today, true));
        Assert.Throws<ArgumentException>(
            () => new OfflineConflictFacts(conflict, Guid.NewGuid(), Guid.Empty, TestOffline.Today, true));
    }

    /// <summary>Проверяет, что применённое исправление требует парковку, место, запись истории и причину.</summary>
    [Fact]
    public void CorrectionRequiresParkingSpotHistoryAndReason()
    {
        var correction = new AppliedSpotCorrection(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Причина");
        Assert.Equal("Причина", correction.Reason);

        Assert.Throws<ArgumentException>(
            () => new AppliedSpotCorrection(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "Причина"));
        Assert.Throws<ArgumentException>(
            () => new AppliedSpotCorrection(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), "Причина"));
        Assert.Throws<ArgumentException>(
            () => new AppliedSpotCorrection(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, "Причина"));
        Assert.Throws<ArgumentException>(
            () => new AppliedSpotCorrection(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "  "));
    }
}
