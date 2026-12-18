using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Access;
using ParkMark.BusinessLogic.Tests.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Offline;

/// <summary>
/// Проверяет офлайн-действия и конфликты через контракт <see cref="IOfflineActionRules"/>: первое получение «Занял» и
/// «Освободить», перепроверку открытого конфликта и его закрытие решением администратора.
/// </summary>
public sealed class OfflineActionRulesTests
{
    private readonly IOfflineActionRules _rules = BusinessLogicServices.Get<IOfflineActionRules>();

    /// <summary>Администратор, который разбирает конфликт.</summary>
    private static readonly Guid AdminId = Guid.NewGuid();

    /// <summary>Сотрудник без действующей брони и занятого места.</summary>
    private static ActorState Idle(params UserTag[] tags) => new(TestUsers.Create(UserRole.Employee, tags), null, null);

    /// <summary>Офлайн-«Занял» сотрудника над местом.</summary>
    private static OccupancyEvent OccupyOf(ActorState actor, SpotFacts spot) =>
        TestOffline.Event(actor.User.Id, spot.Spot.Id, OccupancyStatus.Occupy);

    /// <summary>Офлайн-«Освободить» сотрудника над местом.</summary>
    private static OccupancyEvent ReleaseOf(ActorState actor, SpotFacts spot) =>
        TestOffline.Event(actor.User.Id, spot.Spot.Id, OccupancyStatus.Release);

    // ---------- Первое получение ----------

    /// <summary>Проверяет, что выполнимый офлайн-«Занял» принимается с тем же исходом, что и онлайн.</summary>
    [Fact]
    public void FeasibleOfflineOccupyIsApplied()
    {
        var actor = Idle();
        var spot = TestSpots.Free();

        var decision = _rules.Receive(OccupyOf(actor, spot), actor, spot, permitted: true);

        Assert.Equal(OfflineRuleOutcome.Apply, decision.Outcome);
        Assert.Equal(SyncResult.Accepted, decision.FirstSyncResult);
        Assert.NotNull(decision.Spot);
        Assert.Equal(SpotRuleOutcome.Occupy, decision.Spot.Outcome);
        Assert.Equal(spot.Spot.Id, decision.Spot.SpotId);
        Assert.Null(decision.ConflictHistoryId);
        Assert.Null(decision.Denial);
        Assert.Null(decision.Reason);
    }

    /// <summary>
    /// Проверяет, что офлайн-«Занял» сотрудника с бронью на чужом закреплении, как и онлайн, отменяет его бронь и
    /// вытесняет чужое закрепление.
    /// </summary>
    [Fact]
    public void OfflineOccupyCancelsOwnBookingAndDisplacesHoldLikeOnline()
    {
        var ownBookingId = Guid.NewGuid();
        var otherBookingId = Guid.NewGuid();
        var actor = new ActorState(TestUsers.Create(), ownBookingId, occupiedSpotId: null);
        var spot = TestSpots.HeldBy(otherBookingId);

        var decision = _rules.Receive(OccupyOf(actor, spot), actor, spot, permitted: true);

        Assert.Equal(OfflineRuleOutcome.Apply, decision.Outcome);
        Assert.NotNull(decision.Spot);
        Assert.Equal(ownBookingId, decision.Spot.CancelledBookingId);
        Assert.Equal(otherBookingId, decision.Spot.DisplacedBookingId);
    }

    /// <summary>Проверяет, что выполнимое офлайн-«Освободить» своего места принимается.</summary>
    [Fact]
    public void FeasibleOfflineReleaseIsApplied()
    {
        var actor = Idle();
        var spot = TestSpots.OccupiedBy(actor.User.Id);

        var decision = _rules.Receive(ReleaseOf(actor, spot), actor, spot, permitted: true);

        Assert.Equal(OfflineRuleOutcome.Apply, decision.Outcome);
        Assert.Equal(SyncResult.Accepted, decision.FirstSyncResult);
        Assert.NotNull(decision.Spot);
        Assert.Equal(SpotRuleOutcome.Release, decision.Spot.Outcome);
    }

    /// <summary>
    /// Проверяет, что при первом получении «Освободить» своего места «под вопросом» принимается, как и онлайн:
    /// ожидание ответа владельца держит открытым только уже зарегистрированный конфликт.
    /// </summary>
    [Fact]
    public void OfflineReleaseOfOwnQuestionedSpotIsApplied()
    {
        var actor = Idle();
        var spot = TestSpots.QuestionedFor(actor.User.Id);

        var decision = _rules.Receive(ReleaseOf(actor, spot), actor, spot, permitted: true);

        Assert.Equal(OfflineRuleOutcome.Apply, decision.Outcome);
    }

    /// <summary>Проверяет, что дата на устройстве не ограничивает первое получение: действие прошлых дней проверяется обычно.</summary>
    [Fact]
    public void DeviceDateDoesNotLimitFirstReceipt()
    {
        var actor = Idle();
        var spot = TestSpots.Free();
        var action = TestOffline.Event(
            actor.User.Id, spot.Spot.Id, OccupancyStatus.Occupy, TestOffline.DeviceAt.AddDays(-2));

        var decision = _rules.Receive(action, actor, spot, permitted: true);

        Assert.Equal(OfflineRuleOutcome.Apply, decision.Outcome);
    }

    /// <summary>Проверяет, что офлайн-«Занял» уже занятого другим места становится конфликтом и место не меняет.</summary>
    [Fact]
    public void OfflineOccupyOfOccupiedSpotOpensConflict()
    {
        var actor = Idle();
        var spot = TestSpots.Occupied();

        var decision = _rules.Receive(OccupyOf(actor, spot), actor, spot, permitted: true);

        Assert.Equal(OfflineRuleOutcome.OpenConflict, decision.Outcome);
        Assert.Equal(SyncResult.Conflict, decision.FirstSyncResult);
        Assert.NotNull(decision.Spot);
        Assert.Equal(SpotRuleOutcome.Denied, decision.Spot.Outcome);
        Assert.Equal(SpotRuleDenial.Unavailable, decision.Spot.Denial);
        Assert.Null(decision.ConflictHistoryId);
        Assert.Null(decision.Denial);
    }

    /// <summary>
    /// Проверяет, что любой отказ правил места при первом получении — конфликт, а не отказ: закрытое и общее место,
    /// нет метки, сотрудник уже занимает другое место (решение пользователя 2026-12-07).
    /// </summary>
    [Fact]
    public void AnySpotDenialOnFirstReceiptOpensConflict()
    {
        var idle = Idle();
        var occupying = new ActorState(TestUsers.Create(), activeBookingId: null, occupiedSpotId: Guid.NewGuid());
        var cases = new (ActorState Actor, SpotFacts Spot, SpotRuleDenial Denial)[]
        {
            (idle, TestSpots.Closed(), SpotRuleDenial.Unavailable),
            (idle, TestSpots.Shared(), SpotRuleDenial.Unavailable),
            (idle, TestSpots.Free("A1", SpotTag.Invalid), SpotRuleDenial.MissingTag),
            (occupying, TestSpots.Free(), SpotRuleDenial.AlreadyOccupying)
        };

        foreach (var (actor, spot, denial) in cases)
        {
            var decision = _rules.Receive(OccupyOf(actor, spot), actor, spot, permitted: true);

            Assert.Equal(OfflineRuleOutcome.OpenConflict, decision.Outcome);
            Assert.Equal(SyncResult.Conflict, decision.FirstSyncResult);
            Assert.Equal(denial, decision.Spot?.Denial);
        }
    }

    /// <summary>Проверяет, что офлайн-«Освободить» места, которое занимает не этот сотрудник, становится конфликтом.</summary>
    [Fact]
    public void OfflineReleaseOfSpotNotOccupiedByUserOpensConflict()
    {
        var actor = Idle();

        foreach (var spot in new[] { TestSpots.Occupied(), TestSpots.Free() })
        {
            var decision = _rules.Receive(ReleaseOf(actor, spot), actor, spot, permitted: true);

            Assert.Equal(OfflineRuleOutcome.OpenConflict, decision.Outcome);
            Assert.Equal(SyncResult.Conflict, decision.FirstSyncResult);
            Assert.Equal(SpotRuleDenial.NotOwner, decision.Spot?.Denial);
        }
    }

    /// <summary>Проверяет, что действие без текущих прав отклоняется, даже если место позволяет его выполнить.</summary>
    [Fact]
    public void ActionWithoutPermissionIsRejected()
    {
        var actor = Idle();
        var spot = TestSpots.Free();

        var decision = _rules.Receive(OccupyOf(actor, spot), actor, spot, permitted: false);

        Assert.Equal(OfflineRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SyncResult.Rejected, decision.FirstSyncResult);
        Assert.Equal(OfflineRuleDenial.NotPermitted, decision.Denial);
        Assert.Null(decision.Spot);
        Assert.Null(decision.ConflictHistoryId);
    }

    /// <summary>Проверяет, что действие над несуществующим местом отклоняется, а не становится конфликтом.</summary>
    [Fact]
    public void ActionOnMissingSpotIsRejected()
    {
        var actor = Idle();
        var action = TestOffline.Event(actor.User.Id, Guid.NewGuid(), OccupancyStatus.Occupy);

        var decision = _rules.Receive(action, actor, current: null, permitted: true);

        Assert.Equal(OfflineRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(SyncResult.Rejected, decision.FirstSyncResult);
        Assert.Equal(OfflineRuleDenial.SpotNotFound, decision.Denial);
        Assert.Null(decision.Spot);
    }

    /// <summary>Проверяет, что без прав отказ «нет прав» даётся раньше отказа «нет места».</summary>
    [Fact]
    public void MissingPermissionIsReportedBeforeMissingSpot()
    {
        var actor = Idle();
        var action = TestOffline.Event(actor.User.Id, Guid.NewGuid(), OccupancyStatus.Release);

        var decision = _rules.Receive(action, actor, current: null, permitted: false);

        Assert.Equal(OfflineRuleDenial.NotPermitted, decision.Denial);
    }

    /// <summary>
    /// Проверяет, что несогласованные факты первого получения — событие другого пользователя или места, онлайн-событие
    /// или событие с уже записанным результатом (повтор обрабатывает координация) — дают исключение.
    /// </summary>
    [Fact]
    public void InconsistentReceiveFactsThrow()
    {
        var actor = Idle();
        var spot = TestSpots.Free();
        var otherUserEvent = TestOffline.Event(Guid.NewGuid(), spot.Spot.Id, OccupancyStatus.Occupy);
        var otherSpotEvent = TestOffline.Event(actor.User.Id, Guid.NewGuid(), OccupancyStatus.Occupy);
        var onlineEvent = new OccupancyEvent(
            actor.User.Id, spot.Spot.Id, OccupancyStatus.Occupy, OccupancySource.Online, Guid.NewGuid(),
            TestOffline.DeviceAt, TestOffline.ReceivedAt);
        var repeatedEvent = OccupyOf(actor, spot);
        repeatedEvent.RecordFirstResult(SyncResult.Accepted, TestOffline.ReceivedAt);

        Assert.Throws<ArgumentException>(() => _rules.Receive(otherUserEvent, actor, spot, permitted: true));
        Assert.Throws<ArgumentException>(() => _rules.Receive(otherSpotEvent, actor, spot, permitted: true));
        Assert.Throws<ArgumentException>(() => _rules.Receive(onlineEvent, actor, spot, permitted: true));
        Assert.Throws<ArgumentException>(() => _rules.Receive(repeatedEvent, actor, spot, permitted: true));
    }

    // ---------- Перепроверка конфликта ----------

    /// <summary>Проверяет, что открытый конфликт текущего дня разрешается сам, когда «Занял» стал выполнимым.</summary>
    [Fact]
    public void CurrentDayOccupyConflictResolvesAutomaticallyWhenFeasible()
    {
        var actor = Idle();
        var spot = TestSpots.Free();
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Occupy);

        var decision = _rules.Recheck(conflict, actor, spot, openQuestion: null, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.ResolveAutomatically, decision.Outcome);
        Assert.Equal(conflict.ConflictHistoryId, decision.ConflictHistoryId);
        Assert.NotNull(decision.Spot);
        Assert.Equal(SpotRuleOutcome.Occupy, decision.Spot.Outcome);
        Assert.Equal(spot.Spot.Id, decision.Spot.SpotId);
        Assert.Null(decision.FirstSyncResult);
        Assert.Null(decision.Denial);
        Assert.Null(decision.Reason);
    }

    /// <summary>Проверяет, что конфликт «Освободить» разрешается сам, когда место снова занимает этот сотрудник.</summary>
    [Fact]
    public void CurrentDayReleaseConflictResolvesAutomaticallyWhenFeasible()
    {
        var actor = Idle();
        var spot = TestSpots.OccupiedBy(actor.User.Id);
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Release);

        var decision = _rules.Recheck(conflict, actor, spot, openQuestion: null, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.ResolveAutomatically, decision.Outcome);
        Assert.Equal(SpotRuleOutcome.Release, decision.Spot?.Outcome);
    }

    /// <summary>
    /// Проверяет, что действие, сделанное на устройстве раньше начала текущего занятия места, само не разрешается:
    /// офлайн-«Освободить», отмеченное до того, как сотрудник занял место, не снимает это более позднее занятие, и
    /// конфликт остаётся администратору (Р9).
    /// </summary>
    [Fact]
    public void ActionMadeBeforeCurrentOccupancyStaysOpen()
    {
        var actor = Idle();
        var spot = TestSpots.OccupiedByAt(actor.User.Id, TestOffline.DeviceAt.AddMinutes(10));
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Release);

        var decision = _rules.Recheck(conflict, actor, spot, openQuestion: null, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.KeepOpen, decision.Outcome);
        Assert.Equal(conflict.ConflictHistoryId, decision.ConflictHistoryId);
        Assert.Null(decision.Spot);
    }

    /// <summary>
    /// Проверяет границу правила Р9: действие, сделанное на устройстве в момент начала занятия, раньше него не
    /// сделано, поэтому конфликт разрешается сам, как раньше.
    /// </summary>
    [Fact]
    public void ActionMadeAtStartOfCurrentOccupancyResolves()
    {
        var actor = Idle();
        var spot = TestSpots.OccupiedByAt(actor.User.Id, TestOffline.DeviceAt);
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Release);

        var decision = _rules.Recheck(conflict, actor, spot, openQuestion: null, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.ResolveAutomatically, decision.Outcome);
        Assert.Equal(SpotRuleOutcome.Release, decision.Spot?.Outcome);
    }

    /// <summary>Проверяет, что конфликт прошлого парковочного дня не оживает, даже если действие стало выполнимым.</summary>
    [Fact]
    public void PreviousDayConflictStaysOpenEvenIfFeasible()
    {
        var actor = Idle();
        var spot = TestSpots.Free();
        var conflict = TestOffline.Conflict(
            actor.User.Id, spot.Spot.Id, OccupancyStatus.Occupy, registeredDay: TestOffline.Today.AddDays(-1));

        var decision = _rules.Recheck(conflict, actor, spot, openQuestion: null, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.KeepOpen, decision.Outcome);
        Assert.Equal(conflict.ConflictHistoryId, decision.ConflictHistoryId);
        Assert.Null(decision.Spot);
        Assert.Null(decision.FirstSyncResult);
    }

    /// <summary>Проверяет, что конфликт остаётся открытым, пока действие по-прежнему невыполнимо.</summary>
    [Fact]
    public void ConflictStaysOpenWhileActionIsStillInfeasible()
    {
        var actor = Idle();
        var spot = TestSpots.Occupied();
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Occupy);

        var decision = _rules.Recheck(conflict, actor, spot, openQuestion: null, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.KeepOpen, decision.Outcome);
        Assert.Equal(conflict.ConflictHistoryId, decision.ConflictHistoryId);
        Assert.Equal(SpotRuleDenial.Unavailable, decision.Spot?.Denial);
    }

    /// <summary>Проверяет, что конфликт остаётся открытым, если у сотрудника нет прав на действие сейчас.</summary>
    [Fact]
    public void ConflictStaysOpenWithoutPermission()
    {
        var actor = Idle();
        var spot = TestSpots.Free();
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Occupy);

        var decision = _rules.Recheck(conflict, actor, spot, openQuestion: null, permitted: false, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.KeepOpen, decision.Outcome);
        Assert.Null(decision.Spot);
    }

    /// <summary>Проверяет, что конфликт остаётся открытым, если места больше нет.</summary>
    [Fact]
    public void ConflictStaysOpenWithoutSpot()
    {
        var actor = Idle();
        var conflict = TestOffline.Conflict(actor.User.Id, Guid.NewGuid(), OccupancyStatus.Occupy);

        var decision = _rules.Recheck(conflict, actor, current: null, openQuestion: null, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.KeepOpen, decision.Outcome);
        Assert.Null(decision.Spot);
    }

    /// <summary>
    /// Проверяет, что ожидание ответа владельца оставляет конфликт открытым: место сотрудника «под вопросом», хотя
    /// «Освободить» своего места правила места допускают (решение пользователя 2026-12-07).
    /// </summary>
    [Fact]
    public void ReleaseConflictStaysOpenWhileOwnerAnswerIsAwaited()
    {
        var actor = Idle();
        var spot = TestSpots.QuestionedFor(actor.User.Id);
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Release);

        var decision = _rules.Recheck(conflict, actor, spot, openQuestion: null, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.KeepOpen, decision.Outcome);
        Assert.Equal(conflict.ConflictHistoryId, decision.ConflictHistoryId);
    }

    /// <summary>
    /// Проверяет, что открытый вопрос администратора о текущем занятии сотрудника оставляет конфликт «Освободить»
    /// открытым: место остаётся занятым, а не «под вопросом», но владелец ещё не ответил (решение пользователя
    /// 2026-12-07).
    /// </summary>
    [Fact]
    public void ReleaseConflictStaysOpenWhileAdminQuestionIsAwaited()
    {
        var actor = Idle();
        var spot = TestSpots.OccupiedBy(actor.User.Id);
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Release);
        var question = AdminQuestion(spot, actor.User.Id, TestSpots.OccupiedAt);

        var decision = _rules.Recheck(conflict, actor, spot, question, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.KeepOpen, decision.Outcome);
        Assert.Equal(conflict.ConflictHistoryId, decision.ConflictHistoryId);
        Assert.Null(decision.Spot);
    }

    /// <summary>
    /// Проверяет, что вопрос администратора о прежнем занятии (другая версия занятия) конфликт не держит: он разрешается
    /// сам.
    /// </summary>
    [Fact]
    public void StaleAdminQuestionDoesNotHoldConflict()
    {
        var actor = Idle();
        var spot = TestSpots.OccupiedBy(actor.User.Id);
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Release);
        var question = AdminQuestion(spot, actor.User.Id, TestSpots.OccupiedAt.AddHours(-1));

        var decision = _rules.Recheck(conflict, actor, spot, question, permitted: true, TestOffline.Today);

        Assert.Equal(OfflineRuleOutcome.ResolveAutomatically, decision.Outcome);
        Assert.Equal(SpotRuleOutcome.Release, decision.Spot?.Outcome);
    }

    /// <summary>Проверяет, что вопрос о другом месте — несогласованные факты перепроверки.</summary>
    [Fact]
    public void QuestionAboutAnotherSpotThrows()
    {
        var actor = Idle();
        var spot = TestSpots.OccupiedBy(actor.User.Id);
        var conflict = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Release);
        var question = AdminQuestion(TestSpots.OccupiedBy(actor.User.Id, "B2"), actor.User.Id, TestSpots.OccupiedAt);

        Assert.Throws<ArgumentException>(
            () => _rules.Recheck(conflict, actor, spot, question, permitted: true, TestOffline.Today));
    }

    /// <summary>Открытый вопрос администратора владельцу занятия места с указанной версией занятия.</summary>
    private static OccupancyQuestion AdminQuestion(SpotFacts spot, Guid ownerId, DateTimeOffset occupancyVersion) =>
        new(Guid.NewGuid(), spot.Spot.Id, ownerId, OccupancyQuestionKind.AdminRelease, TestOffline.Today,
            occupancyVersion, adminId: Guid.NewGuid(), adminActionId: Guid.NewGuid());

    /// <summary>
    /// Проверяет, что несогласованные факты перепроверки — закрытый конфликт, другой пользователь, другое место или
    /// другая парковка — дают исключение (решение пользователя 2026-12-07).
    /// </summary>
    [Fact]
    public void InconsistentRecheckFactsThrow()
    {
        var actor = Idle();
        var spot = TestSpots.Free();
        var closed = TestOffline.Conflict(actor.User.Id, spot.Spot.Id, OccupancyStatus.Occupy, isOpen: false);
        var otherUser = TestOffline.Conflict(Guid.NewGuid(), spot.Spot.Id, OccupancyStatus.Occupy);
        var otherSpot = TestOffline.Conflict(actor.User.Id, Guid.NewGuid(), OccupancyStatus.Occupy);
        var otherParking = TestOffline.Conflict(
            actor.User.Id, spot.Spot.Id, OccupancyStatus.Occupy, parkingId: Guid.NewGuid());

        foreach (var conflict in new[] { closed, otherUser, otherSpot, otherParking })
            Assert.Throws<ArgumentException>(
                () => _rules.Recheck(conflict, actor, spot, openQuestion: null, permitted: true, TestOffline.Today));
    }

    // ---------- Решение администратора ----------

    /// <summary>Проверяет, что администратор закрывает конфликт решением без исправления места и с причиной.</summary>
    [Fact]
    public void AdminResolvesConflictWithoutCorrection()
    {
        var conflict = TestOffline.Conflict(Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Occupy);

        var decision = _rules.ResolveByAdmin(conflict, AdminId, correction: null, "Сотрудник уехал");

        Assert.Equal(OfflineRuleOutcome.ResolveByAdmin, decision.Outcome);
        Assert.Equal(conflict.ConflictHistoryId, decision.ConflictHistoryId);
        Assert.Equal("Сотрудник уехал", decision.Reason);
        Assert.Equal(AdminId, decision.ResolvedBy);
        Assert.Null(decision.CorrectionHistoryId);
        Assert.Null(decision.Spot);
        Assert.Null(decision.FirstSyncResult);
        Assert.Null(decision.Denial);
    }

    /// <summary>Проверяет, что решение администратора с исправлением места ссылается на запись истории исправления.</summary>
    [Fact]
    public void AdminResolutionWithCorrectionReferencesIt()
    {
        var spotId = Guid.NewGuid();
        var conflict = TestOffline.Conflict(Guid.NewGuid(), spotId, OccupancyStatus.Occupy);
        var correction = TestOffline.Correction(spotId);

        var decision = _rules.ResolveByAdmin(conflict, AdminId, correction, "Место освобождено");

        Assert.Equal(OfflineRuleOutcome.ResolveByAdmin, decision.Outcome);
        Assert.Equal(correction.CorrectionHistoryId, decision.CorrectionHistoryId);
        Assert.Equal("Место освобождено", decision.Reason);
    }

    /// <summary>Проверяет, что открытый конфликт прошлого парковочного дня остаётся администратору и закрывается его решением.</summary>
    [Fact]
    public void AdminResolvesPreviousDayConflict()
    {
        var conflict = TestOffline.Conflict(
            Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Release, registeredDay: TestOffline.Today.AddDays(-3));

        var decision = _rules.ResolveByAdmin(conflict, AdminId, correction: null, "Разобрано");

        Assert.Equal(OfflineRuleOutcome.ResolveByAdmin, decision.Outcome);
    }

    /// <summary>Проверяет, что разрешённый конфликт повторно не разрешается: отказ «уже разрешён».</summary>
    [Fact]
    public void ResolvedConflictCannotBeResolvedAgain()
    {
        var conflict = TestOffline.Conflict(Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Occupy, isOpen: false);

        var decision = _rules.ResolveByAdmin(conflict, AdminId, correction: null, "Ещё раз");

        Assert.Equal(OfflineRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(OfflineRuleDenial.AlreadyResolved, decision.Denial);
        Assert.Equal(conflict.ConflictHistoryId, decision.ConflictHistoryId);
        Assert.Null(decision.FirstSyncResult);
        Assert.Null(decision.Reason);
        Assert.Null(decision.ResolvedBy);
        Assert.Null(decision.CorrectionHistoryId);
    }

    /// <summary>Проверяет, что без причины конфликт не закрывается: отказ «нет причины».</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ResolutionWithoutReasonIsDenied(string? reason)
    {
        var conflict = TestOffline.Conflict(Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Occupy);

        var decision = _rules.ResolveByAdmin(conflict, AdminId, correction: null, reason);

        Assert.Equal(OfflineRuleOutcome.Denied, decision.Outcome);
        Assert.Equal(OfflineRuleDenial.MissingReason, decision.Denial);
        Assert.Null(decision.FirstSyncResult);
        Assert.Null(decision.Reason);
    }

    /// <summary>Проверяет, что решение без администратора — несогласованные факты.</summary>
    [Fact]
    public void ResolutionWithoutAdminThrows()
    {
        var conflict = TestOffline.Conflict(Guid.NewGuid(), Guid.NewGuid(), OccupancyStatus.Occupy);

        Assert.Throws<ArgumentException>(() => _rules.ResolveByAdmin(conflict, Guid.Empty, correction: null, "Причина"));
    }

    /// <summary>Проверяет, что исправление другого места или другой парковки — несогласованные факты.</summary>
    [Fact]
    public void CorrectionOfAnotherSpotOrParkingThrows()
    {
        var spotId = Guid.NewGuid();
        var conflict = TestOffline.Conflict(Guid.NewGuid(), spotId, OccupancyStatus.Occupy);

        Assert.Throws<ArgumentException>(
            () => _rules.ResolveByAdmin(conflict, AdminId, TestOffline.Correction(Guid.NewGuid()), "Причина"));
        Assert.Throws<ArgumentException>(
            () => _rules.ResolveByAdmin(conflict, AdminId, TestOffline.Correction(spotId, Guid.NewGuid()), "Причина"));
    }
}
