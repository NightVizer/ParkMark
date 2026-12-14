using ParkMark.BusinessLogic.Parking;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Parking;

/// <summary>
/// Проверяет ночную проверку через контракт <see cref="INightCheckRules"/>: в полночь парковки занятое место
/// помечается «под вопросом» и владельцу адресуется вопрос, остальные места не меняются.
/// </summary>
public sealed class NightCheckRulesTests
{
    private readonly INightCheckRules _rules = BusinessLogicServices.Get<INightCheckRules>();

    /// <summary>Проверяет, что занятое место помечается «под вопросом», а вопрос адресуется владельцу в полночь.</summary>
    [Fact]
    public void OccupiedSpotIsMarkedAndOwnerAsked()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.OccupiedBy(ownerId);

        var decision = _rules.OpenNightCheck(spot, TestSpots.NightDay, TestSpots.Midnight);

        Assert.Equal(NightOccupancyOutcome.MarkAndAsk, decision.Outcome);
        Assert.Equal(spot.Spot.Id, decision.SpotId);
        Assert.Equal(ownerId, decision.OwnerId);
        Assert.Equal(TestSpots.NightDay, decision.ParkingDay);
        Assert.Equal(TestSpots.Midnight, decision.QuestionAt);
        Assert.Null(decision.Denial);
    }

    /// <summary>Проверяет, что занятое место, закрытое администратором без освобождения, тоже проверяется.</summary>
    [Fact]
    public void SpotClosedWhileOccupiedIsMarkedAndOwnerAsked()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.ClosedWhileOccupiedBy(ownerId);

        var decision = _rules.OpenNightCheck(spot, TestSpots.NightDay, TestSpots.Midnight);

        Assert.Equal(NightOccupancyOutcome.MarkAndAsk, decision.Outcome);
        Assert.Equal(ownerId, decision.OwnerId);
    }

    /// <summary>Проверяет, что незанятые места — свободное, закреплённое, закрытое и общее — не меняются.</summary>
    [Fact]
    public void UnoccupiedSpotsAreUnchanged()
    {
        var spots = new[]
        {
            TestSpots.Free(), TestSpots.HeldBy(Guid.NewGuid()), TestSpots.Closed(), TestSpots.ClosedLater(),
            TestSpots.Shared()
        };

        foreach (var spot in spots)
        {
            var decision = _rules.OpenNightCheck(spot, TestSpots.NightDay, TestSpots.Midnight);

            Assert.Equal(NightOccupancyOutcome.NoChange, decision.Outcome);
            Assert.Equal(spot.Spot.Id, decision.SpotId);
            Assert.Equal(TestSpots.NightDay, decision.ParkingDay);
            Assert.Null(decision.OwnerId);
            Assert.Null(decision.QuestionAt);
            Assert.Null(decision.Denial);
        }
    }

    /// <summary>
    /// Проверяет, что занятие с полуночи и позже не проверяется: оно относится к новому парковочному дню, и ответ
    /// «ещё здесь» модель приняла бы только на следующие сутки.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OccupancyFromMidnightIsUnchanged(int minutesAfterMidnight)
    {
        var spot = TestSpots.OccupiedByAt(Guid.NewGuid(), TestSpots.Midnight.AddMinutes(minutesAfterMidnight));

        var decision = _rules.OpenNightCheck(spot, TestSpots.NightDay, TestSpots.Midnight);

        Assert.Equal(NightOccupancyOutcome.NoChange, decision.Outcome);
        Assert.Null(decision.OwnerId);
    }

    /// <summary>Проверяет, что занятие за миг до полуночи проверяется: в полночь оно уже было.</summary>
    [Fact]
    public void OccupancyJustBeforeMidnightIsMarkedAndOwnerAsked()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.OccupiedByAt(ownerId, TestSpots.Midnight.AddTicks(-1));

        var decision = _rules.OpenNightCheck(spot, TestSpots.NightDay, TestSpots.Midnight);

        Assert.Equal(NightOccupancyOutcome.MarkAndAsk, decision.Outcome);
        Assert.Equal(ownerId, decision.OwnerId);
    }

    /// <summary>
    /// Проверяет, что место, оставшееся «под вопросом» без ответа, в следующую полночь спрашивается снова — на новый
    /// парковочный день (решение пользователя 2026-12-07).
    /// </summary>
    [Fact]
    public void SpotLeftQuestionedIsAskedAgainNextMidnight()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);
        var nextMidnight = TestSpots.Midnight.AddDays(1);
        var nextDay = TestSpots.NightDay.AddDays(1);

        var decision = _rules.OpenNightCheck(spot, nextDay, nextMidnight);

        Assert.Equal(NightOccupancyOutcome.MarkAndAsk, decision.Outcome);
        Assert.Equal(ownerId, decision.OwnerId);
        Assert.Equal(nextDay, decision.ParkingDay);
        Assert.Equal(nextMidnight, decision.QuestionAt);
    }

    /// <summary>Проверяет, что подтверждённое занятие в следующую полночь спрашивается снова.</summary>
    [Fact]
    public void ConfirmedOccupancyIsAskedAgainNextMidnight()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.NightConfirmedFor(ownerId, TestSpots.Midnight.AddMinutes(5));
        var nextMidnight = TestSpots.Midnight.AddDays(1);

        var decision = _rules.OpenNightCheck(spot, TestSpots.NightDay.AddDays(1), nextMidnight);

        Assert.Equal(NightOccupancyOutcome.MarkAndAsk, decision.Outcome);
        Assert.Equal(ownerId, decision.OwnerId);
    }

    /// <summary>
    /// Проверяет, что повтор проверки той же полуночи ничего не меняет: место уже спрошено в эту полночь или занятие
    /// уже подтверждено после неё.
    /// </summary>
    [Fact]
    public void RepeatedCheckOfSameMidnightIsUnchanged()
    {
        var ownerId = Guid.NewGuid();
        var spots = new[]
        {
            TestSpots.QuestionedFor(ownerId), TestSpots.NightConfirmedFor(ownerId, TestSpots.Midnight.AddMinutes(5))
        };

        foreach (var spot in spots)
        {
            var decision = _rules.OpenNightCheck(spot, TestSpots.NightDay, TestSpots.Midnight);

            Assert.Equal(NightOccupancyOutcome.NoChange, decision.Outcome);
            Assert.Null(decision.OwnerId);
            Assert.Null(decision.QuestionAt);
        }
    }

    /// <summary>
    /// Проверяет, что повтор второй полуночи без ответа ничего не меняет: отметка «под вопросом» запоминает время
    /// вопроса каждой ночи, а не только первой (решение 21 доски координации, 2026-12-12). Иначе повтор спросил бы снова.
    /// </summary>
    [Fact]
    public void RepeatedCheckOfSecondUnansweredMidnightIsUnchanged()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);
        var nextMidnight = TestSpots.Midnight.AddDays(1);
        var nextDay = TestSpots.NightDay.AddDays(1);
        var second = _rules.OpenNightCheck(spot, nextDay, nextMidnight);
        spot.Spot.MarkQuestioned(second.QuestionAt!.Value);

        var repeated = _rules.OpenNightCheck(spot, nextDay, nextMidnight);

        Assert.Equal(NightOccupancyOutcome.NoChange, repeated.Outcome);
        Assert.Equal(nextMidnight, spot.Spot.QuestionedAt);
    }

    /// <summary>Проверяет, что без фактов о месте проверка не выполняется.</summary>
    [Fact]
    public void MissingSpotIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.OpenNightCheck(null!, TestSpots.NightDay, TestSpots.Midnight));
    }
}
