using ParkMark.BusinessLogic.Parking;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Parking;

/// <summary>
/// Проверяет ответы владельца занятия через контракт <see cref="IOccupancyReplyRules"/>: на ночной вопрос и на вопрос
/// администратора. Ответ принимается только от владельца, только на вопрос своего вида и только для той же версии
/// занятия.
/// </summary>
public sealed class OccupancyReplyRulesTests
{
    private static readonly Guid AdminId = Guid.NewGuid();

    private readonly IOccupancyReplyRules _rules = BusinessLogicServices.Get<IOccupancyReplyRules>();

    /// <summary>Ночной вопрос владельцу о месте; версия занятия по умолчанию — момент занятия тестовых мест.</summary>
    private static OccupancyQuestion NightQuestion(SpotFacts spot, Guid ownerId, DateTimeOffset? version = null) =>
        new(Guid.NewGuid(), spot.Spot.Id, ownerId, OccupancyQuestionKind.Night, TestSpots.NightDay,
            version ?? TestSpots.OccupiedAt);

    /// <summary>Вопрос администратора владельцу о месте; версия занятия по умолчанию — момент занятия тестовых мест.</summary>
    private static OccupancyQuestion AdminQuestion(SpotFacts spot, Guid ownerId, DateTimeOffset? version = null) =>
        new(Guid.NewGuid(), spot.Spot.Id, ownerId, OccupancyQuestionKind.AdminRelease, TestSpots.NightDay,
            version ?? TestSpots.OccupiedAt, AdminId, Guid.NewGuid());

    /// <summary>Проверяет, что ответ «ещё здесь» на ночной вопрос подтверждает занятие владельца.</summary>
    [Fact]
    public void StillHereConfirmsOccupancy()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);

        var decision = _rules.ResolveNightReply(spot, NightQuestion(spot, ownerId), ownerId, stillHere: true);

        Assert.Equal(NightOccupancyOutcome.Confirm, decision.Outcome);
        Assert.Equal(spot.Spot.Id, decision.SpotId);
        Assert.Equal(ownerId, decision.OwnerId);
        Assert.Equal(TestSpots.NightDay, decision.ParkingDay);
        Assert.Null(decision.QuestionAt);
        Assert.Null(decision.Denial);
    }

    /// <summary>Проверяет, что ответ «уехал» на ночной вопрос освобождает место.</summary>
    [Fact]
    public void LeftReleasesSpot()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);

        var decision = _rules.ResolveNightReply(spot, NightQuestion(spot, ownerId), ownerId, stillHere: false);

        Assert.Equal(NightOccupancyOutcome.Release, decision.Outcome);
        Assert.Equal(spot.Spot.Id, decision.SpotId);
        Assert.Equal(ownerId, decision.OwnerId);
        Assert.Equal(TestSpots.NightDay, decision.ParkingDay);
        Assert.Null(decision.QuestionAt);
        Assert.Null(decision.Denial);
    }

    /// <summary>
    /// Проверяет, что ночной ответ на изменившееся занятие ничего не меняет: место уже не «под вопросом» (ответ уже
    /// принят), освобождено, занято заново этим же владельцем (другая версия) или другим сотрудником.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NightReplyForChangedOccupancyIsUnchanged(bool stillHere)
    {
        var ownerId = Guid.NewGuid();
        var spots = new[]
        {
            TestSpots.OccupiedBy(ownerId),
            TestSpots.NightConfirmedFor(ownerId, TestSpots.Midnight.AddMinutes(5)),
            TestSpots.Free(),
            TestSpots.QuestionedFor(ownerId, TestSpots.OccupiedAt.AddHours(1)),
            TestSpots.QuestionedFor(Guid.NewGuid())
        };

        foreach (var spot in spots)
        {
            var decision = _rules.ResolveNightReply(spot, NightQuestion(spot, ownerId), ownerId, stillHere);

            Assert.Equal(NightOccupancyOutcome.NoChange, decision.Outcome);
            Assert.Equal(spot.Spot.Id, decision.SpotId);
            Assert.Equal(TestSpots.NightDay, decision.ParkingDay);
            Assert.Null(decision.OwnerId);
            Assert.Null(decision.Denial);
        }
    }

    /// <summary>Проверяет, что на ночной вопрос не может ответить не его адресат: отказ «не владелец».</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NightReplyFromOtherUserIsDenied(bool stillHere)
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);

        var decision = _rules.ResolveNightReply(spot, NightQuestion(spot, ownerId), Guid.NewGuid(), stillHere);

        Assert.Equal(NightOccupancyOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.NotOwner, decision.Denial);
        Assert.Equal(spot.Spot.Id, decision.SpotId);
        Assert.Null(decision.OwnerId);
    }

    /// <summary>Проверяет, что ночной ответ на вопрос администратора не принимается: отказ «не тот вопрос».</summary>
    [Fact]
    public void NightReplyToAdminQuestionIsDenied()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);

        var decision = _rules.ResolveNightReply(spot, AdminQuestion(spot, ownerId), ownerId, stillHere: true);

        Assert.Equal(NightOccupancyOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.WrongTarget, decision.Denial);
    }

    /// <summary>Проверяет, что вид вопроса проверяется раньше владельца: чужой ответ не на тот вопрос — «не тот вопрос».</summary>
    [Fact]
    public void WrongTargetIsCheckedBeforeOwner()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);

        var night = _rules.ResolveNightReply(spot, AdminQuestion(spot, ownerId), Guid.NewGuid(), stillHere: true);
        var admin = _rules.ResolveAdminReply(spot, NightQuestion(spot, ownerId), Guid.NewGuid(), willMove: true);

        Assert.Equal(SpotRuleDenial.WrongTarget, night.Denial);
        Assert.Equal(SpotRuleDenial.WrongTarget, admin.Denial);
    }

    /// <summary>Проверяет, что «чужой» ответ на изменившееся занятие — отказ «не владелец», а не «без изменений».</summary>
    [Fact]
    public void OwnerIsCheckedBeforeOccupancyVersion()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.Free();

        var night = _rules.ResolveNightReply(spot, NightQuestion(spot, ownerId), Guid.NewGuid(), stillHere: false);
        var admin = _rules.ResolveAdminReply(spot, AdminQuestion(spot, ownerId), Guid.NewGuid(), willMove: true);

        Assert.Equal(SpotRuleDenial.NotOwner, night.Denial);
        Assert.Equal(SpotRuleDenial.NotOwner, admin.Denial);
    }

    /// <summary>Проверяет, что ответ «уберу» на вопрос администратора сразу освобождает место и адресует ответ администратору.</summary>
    [Fact]
    public void WillMoveReleasesSpot()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.OccupiedBy(ownerId);

        var decision = _rules.ResolveAdminReply(spot, AdminQuestion(spot, ownerId), ownerId, willMove: true);

        Assert.Equal(AdminCorrectionOutcome.Release, decision.Outcome);
        Assert.Equal([spot.Spot.Id], decision.SpotIds);
        Assert.Equal([ownerId], decision.RecipientIds);
        Assert.Equal(AdminId, decision.AdminReplyRecipientId);
        Assert.Empty(decision.CompletedBookingIds);
        Assert.Empty(decision.DisplacedBookingIds);
        Assert.Null(decision.CancelledBookingId);
        Assert.Null(decision.AssigneeId);
        Assert.Null(decision.Reason);
        Assert.Null(decision.Denial);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что «уберу» на месте назначенной брони называет эту бронь — её завершают, как при освобождении администратором.</summary>
    [Fact]
    public void WillMoveNamesAssignedBooking()
    {
        var ownerId = Guid.NewGuid();
        var bookingId = Guid.NewGuid();
        var spot = TestSpots.AssignedTo(ownerId, bookingId);

        var decision = _rules.ResolveAdminReply(spot, AdminQuestion(spot, ownerId), ownerId, willMove: true);

        Assert.Equal(AdminCorrectionOutcome.Release, decision.Outcome);
        Assert.Equal([bookingId], decision.CompletedBookingIds);
    }

    /// <summary>Проверяет, что ответ «нет» сохраняет занятие, а ответ адресуется администратору.</summary>
    [Fact]
    public void DeclineKeepsOccupancy()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.AssignedTo(ownerId, Guid.NewGuid());

        var decision = _rules.ResolveAdminReply(spot, AdminQuestion(spot, ownerId), ownerId, willMove: false);

        Assert.Equal(AdminCorrectionOutcome.OwnerDeclined, decision.Outcome);
        Assert.Equal([spot.Spot.Id], decision.SpotIds);
        Assert.Equal(AdminId, decision.AdminReplyRecipientId);
        Assert.Empty(decision.RecipientIds);
        Assert.Empty(decision.CompletedBookingIds);
        Assert.Null(decision.Reason);
        Assert.Null(decision.Denial);
        Assert.False(decision.ReducesCapacity);
    }

    /// <summary>Проверяет, что на вопрос администратора можно ответить и пока место «под вопросом» ночной проверки.</summary>
    [Fact]
    public void AdminReplyIsAcceptedForQuestionedSpot()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);

        var decision = _rules.ResolveAdminReply(spot, AdminQuestion(spot, ownerId), ownerId, willMove: true);

        Assert.Equal(AdminCorrectionOutcome.Release, decision.Outcome);
        Assert.Equal([ownerId], decision.RecipientIds);
    }

    /// <summary>
    /// Проверяет, что ответ на вопрос администратора для изменившегося занятия ничего не меняет: место освобождено,
    /// занято заново этим же владельцем (другая версия) или занято другим сотрудником в тот же момент.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AdminReplyForChangedOccupancyIsUnchanged(bool willMove)
    {
        var ownerId = Guid.NewGuid();
        var spots = new[]
        {
            TestSpots.Free(),
            TestSpots.OccupiedByAt(ownerId, TestSpots.OccupiedAt.AddHours(1)),
            TestSpots.OccupiedBy(Guid.NewGuid())
        };

        foreach (var spot in spots)
        {
            var decision = _rules.ResolveAdminReply(spot, AdminQuestion(spot, ownerId), ownerId, willMove);

            Assert.Equal(AdminCorrectionOutcome.NoChange, decision.Outcome);
            Assert.Equal([spot.Spot.Id], decision.SpotIds);
            Assert.Empty(decision.RecipientIds);
            Assert.Empty(decision.CompletedBookingIds);
            Assert.Null(decision.AdminReplyRecipientId);
            Assert.Null(decision.Denial);
        }
    }

    /// <summary>Проверяет, что на вопрос администратора не может ответить не его адресат, в том числе сам администратор.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AdminReplyFromOtherUserIsDenied(bool willMove)
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.OccupiedBy(ownerId);

        foreach (var userId in new[] { Guid.NewGuid(), AdminId })
        {
            var decision = _rules.ResolveAdminReply(spot, AdminQuestion(spot, ownerId), userId, willMove);

            Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
            Assert.Equal(SpotRuleDenial.NotOwner, decision.Denial);
            Assert.Equal([spot.Spot.Id], decision.SpotIds);
            Assert.Empty(decision.RecipientIds);
            Assert.Null(decision.AdminReplyRecipientId);
        }
    }

    /// <summary>Проверяет, что ответ на вопрос администратора на ночной вопрос не принимается: отказ «не тот вопрос».</summary>
    [Fact]
    public void AdminReplyToNightQuestionIsDenied()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);

        var decision = _rules.ResolveAdminReply(spot, NightQuestion(spot, ownerId), ownerId, willMove: true);

        Assert.Equal(AdminCorrectionOutcome.Denied, decision.Outcome);
        Assert.Equal(SpotRuleDenial.WrongTarget, decision.Denial);
    }

    /// <summary>Проверяет, что вопрос о другом месте — несогласованные факты, а не отказ.</summary>
    [Fact]
    public void QuestionAboutOtherSpotIsRejected()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);
        var other = TestSpots.QuestionedFor(ownerId, number: "A2");

        Assert.Throws<ArgumentException>(
            () => _rules.ResolveNightReply(spot, NightQuestion(other, ownerId), ownerId, stillHere: true));
        Assert.Throws<ArgumentException>(
            () => _rules.ResolveAdminReply(spot, AdminQuestion(other, ownerId), ownerId, willMove: true));
    }

    /// <summary>Проверяет, что без фактов о месте, вопроса или отвечающего ответ не разбирается.</summary>
    [Fact]
    public void MissingArgumentsAreRejected()
    {
        var ownerId = Guid.NewGuid();
        var spot = TestSpots.QuestionedFor(ownerId);
        var night = NightQuestion(spot, ownerId);
        var admin = AdminQuestion(spot, ownerId);

        Assert.Throws<ArgumentNullException>(() => _rules.ResolveNightReply(null!, night, ownerId, true));
        Assert.Throws<ArgumentNullException>(() => _rules.ResolveNightReply(spot, null!, ownerId, true));
        Assert.Throws<ArgumentException>(() => _rules.ResolveNightReply(spot, night, Guid.Empty, true));
        Assert.Throws<ArgumentNullException>(() => _rules.ResolveAdminReply(null!, admin, ownerId, true));
        Assert.Throws<ArgumentNullException>(() => _rules.ResolveAdminReply(spot, null!, ownerId, true));
        Assert.Throws<ArgumentException>(() => _rules.ResolveAdminReply(spot, admin, Guid.Empty, true));
    }
}
