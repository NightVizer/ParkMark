using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Coordination.History;
using ParkMark.Coordination.Notifications;
using ParkMark.Coordination.Scenarios;
using ParkMark.ExternalChannels.Map;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.SpotChanges;

/// <summary>Итог изменения места.</summary>
/// <param name="HistoryId">Главная запись истории изменения или <see langword="null"/>, если она не записана.</param>
/// <param name="ChangedSpotIds">Изменённые места.</param>
internal sealed record SpotChangeResult(Guid? HistoryId, IReadOnlyList<Guid> ChangedSpotIds);

/// <summary>
/// Согласование изменений места: изменение и его последствия применяются в транзакции вызывающего сценария, а сигнал
/// «карта изменилась» уходит один раз на сценарий после фиксации. Транзакцию не открывает и не фиксирует. После
/// последствий для броней открытые офлайн-конфликты изменённого места перепроверяются: первый разрешимый применяется
/// автоматически, не больше одного на место за сценарий.
/// </summary>
internal interface ISpotChangeCoordinator
{
    /// <summary>
    /// Применяет решение правил о «Занял» или «Освободить» по сохранённой отметке <paramref name="occupancyEvent"/>:
    /// меняет место, пишет историю SpotOccupied или SpotReleased и регистрирует сигнал карты. Последствия для броней
    /// по порядку: освобождение завершает назначенную бронь места; «Занял» отменяет свою бронь сотрудника; наступившие
    /// сроки ожидающих броней применяются (истечение, предложение продления); брони перераспределяются (отмена «Мест нет»
    /// при вместимости 0, замена вытесненного закрепления, а при освобождении — продвижение очереди); закрепления, снятые
    /// отменой или истечением, получает очередь.
    /// </summary>
    Task<SpotChangeResult> ApplyManualAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        ActorState actor,
        SpotDecision decision,
        OccupancyEvent occupancyEvent,
        CancellationToken ct);

    /// <summary>
    /// «Я приехал»: занимает место, уже назначенное брони <paramref name="booking"/>, и пишет SpotOccupied. Последствия —
    /// как у ручного занятия без вытесненных (наступившие сроки ожидающих броней, отмена «Мест нет» броней, у владельцев
    /// которых вместимость стала 0), затем собственное закрепление на другом месте <paramref name="previousHeldSpotId"/>
    /// и закрепления, снятые отменой или истечением, получает очередь.
    /// </summary>
    Task<SpotChangeResult> ApplyArrivalAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User user,
        Booking booking,
        Guid? previousHeldSpotId,
        CancellationToken ct);

    /// <summary>
    /// Применяет решение правил о действии администратора <paramref name="admin"/> (<paramref name="actionId"/> — его
    /// действие над одним местом; у «Освободить все» нет): меняет места, пишет AdminCorrection на каждое место от имени
    /// администратора, уведомляет владельцев занятий и регистрирует сигнал карты. Вопрос владельцу место не меняет:
    /// пишется запись, сохраняется вопрос, уходит уведомление. Последствия для броней — как у изменения места:
    /// освобождение завершает назначенные брони от имени администратора, назначение отменяет бронь получателя
    /// <paramref name="assignee"/>, брони перераспределяются, снятые закрепления получает очередь.
    /// </summary>
    Task<SpotChangeResult> ApplyAdminAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User admin,
        Guid? actionId,
        AdminCorrectionDecision decision,
        User? assignee,
        CancellationToken ct);

    /// <summary>
    /// Применяет ответ владельца на вопрос администратора <paramref name="question"/>: «уберу» освобождает место
    /// (SpotReleased от имени владельца, уведомление ему, назначенная бронь завершается, брони перераспределяются),
    /// «нет» ничего не меняет и в историю не пишется. В обоих случаях вопрос закрывается с ответом.
    /// </summary>
    Task<SpotChangeResult> ApplyOwnerReplyAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User owner,
        AdminQuestion question,
        AdminCorrectionDecision decision,
        CancellationToken ct);

    /// <summary>
    /// Применяет вопрос ночной проверки к месту: помечает его «под вопросом» временем полуночи, пишет NightQuestioned
    /// без инициатора и задаёт владельцу ночной вопрос; сигнал карты — если статус места изменился. Нужно только само
    /// место: брони и другие места не читаются, поэтому испорченные данные остальной парковки вопросу не мешают.
    /// </summary>
    Task<SpotChangeResult> AskNightAsync(
        ScenarioScope scope,
        Guid parkingId,
        ParkingSpot spot,
        NightOccupancyDecision decision,
        CancellationToken ct);

    /// <summary>
    /// Применяет решение ответа на ночной вопрос. «Ещё здесь» продлевает занятие на следующий день и пишет
    /// NightConfirmed от имени владельца без уведомления. «Уехал» освобождает место (SpotReleased от имени владельца,
    /// итог ответа ему), завершает назначенную бронь места и перераспределяет брони. Сигнал карты — если статус места
    /// изменился. Вопрос в полночь — <see cref="AskNightAsync"/>.
    /// </summary>
    Task<SpotChangeResult> ApplyNightAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        NightOccupancyDecision decision,
        CancellationToken ct);

    /// <summary>
    /// Отмена или истечение брони сняли её скрытое закрепление: освободившееся место получает первая подходящая бронь
    /// виртуальной очереди. Закрепление скрыто, поэтому статус брони не меняется, в историю это не пишется, а карта не
    /// меняется. Сначала применяются наступившие сроки ожидающих броней (Р7): бронь с прошедшим сроком истекает, а не
    /// получает место.
    /// </summary>
    Task ReleaseHoldAsync(ScenarioScope scope, ParkingSnapshot snapshot, CancellationToken ct);

    /// <summary>
    /// Перед командой, которая выбирает место («Я приехал», создание брони), применяет наступившие сроки ожидающих
    /// броней, кроме брони команды <paramref name="exceptBookingId"/>, а места, освобождённые истечением, отдаёт
    /// виртуальной очереди (Р13): решение видит то же, что при вовремя выполненном задании срока.
    /// </summary>
    Task ApplyDueDeadlinesAsync(ScenarioScope scope, ParkingSnapshot snapshot, Guid? exceptBookingId, CancellationToken ct);
}

/// <summary>Набор последствий одного изменения мест.</summary>
/// <param name="Spots">Изменённые места.</param>
/// <param name="InitiatorId">Кто изменил места: от его имени завершаются назначенные брони и отменяется бронь.</param>
/// <param name="CompletedBookingIds">Назначенные брони освобождённых мест.</param>
/// <param name="CancelledBookingId">Бронь действующего лица или получателя назначения, которую изменение отменяет.</param>
/// <param name="Displaced">Брони, чьё скрытое закрепление изменение сняло.</param>
/// <param name="Trigger">Повод перераспределения.</param>
internal sealed record SpotChangeSet(
    IReadOnlyList<ParkingSpot> Spots,
    Guid InitiatorId,
    IReadOnlyList<Guid> CompletedBookingIds,
    Guid? CancelledBookingId,
    IReadOnlySet<Guid> Displaced,
    RebalanceTrigger Trigger);

/// <summary>Реализует <see cref="ISpotChangeCoordinator"/>.</summary>
internal sealed class SpotChangeCoordinator(
    IHistoryRecorder history,
    IBookingSpotChangeRules spotChangeRules,
    IBookingRules bookingRules,
    BookingLifecycle lifecycle,
    OccupancyQuestionStore questions,
    INotificationOutbox notifications,
    OfflineConflictRechecker rechecker,
    IMapUpdatePublisher map) : ISpotChangeCoordinator
{
    private const string MapSignalKey = "map-updated";

    private static readonly IReadOnlySet<Guid> NoneDisplaced = new HashSet<Guid>();

    /// <inheritdoc />
    public async Task<SpotChangeResult> ApplyManualAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        ActorState actor,
        SpotDecision decision,
        OccupancyEvent occupancyEvent,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(occupancyEvent);

        return await ApplyManualDecisionAsync(
            scope,
            snapshot,
            actor.User,
            decision,
            (spot, previous, action) => history.RecordOccupancyAsync(
                scope, snapshot.Parking.Id, action, spot, previous, occupancyEvent, ct),
            ct);
    }

    /// <summary>
    /// Меняет место по решению правил «Занял» или «Освободить» от имени <paramref name="user"/>, пишет историю через
    /// <paramref name="record"/> (место, статус до, действие) и применяет последствия, как у ручного действия.
    /// </summary>
    private async Task<SpotChangeResult> ApplyManualDecisionAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User user,
        SpotDecision decision,
        Func<ParkingSpot, SpotStatus, HistoryActionType, Task<Guid?>> record,
        CancellationToken ct)
    {
        var spot = SpotIn(snapshot, decision.SpotId);
        var assignedBookingId = snapshot.Facts(spot).AssignedBookingId;
        var previous = spot.Status;
        var (action, trigger) = decision.Outcome switch
        {
            SpotRuleOutcome.Occupy => (Occupy(spot, user, scope.Now), RebalanceTrigger.ManualOccupy),
            SpotRuleOutcome.Release => (Release(spot, user, scope.Now), RebalanceTrigger.SpotStateChanged),
            var outcome => throw new InvalidOperationException($"Решение {outcome} не меняет место вручную.")
        };

        var historyId = await record(spot, previous, action);
        PublishAfterCommit(scope, snapshot.Parking.Id, spot.Id);

        IReadOnlyList<Guid> completed = decision.Outcome == SpotRuleOutcome.Release && assignedBookingId is { } assignedId
            ? [assignedId]
            : [];
        var displaced = decision.DisplacedBookingId is { } displacedId ? new HashSet<Guid> { displacedId } : NoneDisplaced;
        await ApplyConsequencesAsync(scope, snapshot, new SpotChangeSet(
            [spot], user.Id, completed, decision.CancelledBookingId, displaced, trigger), ct);

        return new SpotChangeResult(historyId, [spot.Id]);
    }

    /// <summary>
    /// Шаг 5 последствий: перепроверяет открытые конфликты изменённых мест и применяет первое автоматическое
    /// разрешение каждого места — как «Занял» или «Освободить» автора конфликта: OfflineConflictResolved без
    /// инициатора со ссылкой на конфликт, уведомление администраторам и последствия для броней.
    /// </summary>
    private async Task RecheckConflictsAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        IReadOnlyList<ParkingSpot> spots,
        CancellationToken ct)
    {
        foreach (var changed in spots)
        {
            if (await rechecker.FindResolvableAsync(scope, snapshot, changed.Id, ct) is not { } recheck)
                continue;

            var conflict = recheck.Conflict;
            var decision = recheck.Decision.Spot
                ?? throw new InvalidOperationException($"У разрешения конфликта {conflict.ConflictHistoryId} нет решения места.");
            await ApplyManualDecisionAsync(
                scope,
                snapshot,
                recheck.Author.User,
                decision,
                async (spot, previous, _) =>
                {
                    var historyId = await history.RecordConflictResolvedAsync(
                        scope,
                        snapshot.Parking.Id,
                        new ConflictResolutionEvent(
                            spot,
                            previous,
                            conflict.Action,
                            conflict.ConflictHistoryId,
                            AdminId: null,
                            Reason: null,
                            CorrectionHistoryId: null),
                        ct);
                    await notifications.AddForConflictAsync(
                        scope, recheck.Decision, EventKeys.ConflictResolved(conflict.ConflictHistoryId), historyId, ct);
                    return historyId;
                },
                ct);
        }
    }

    /// <inheritdoc />
    public async Task<SpotChangeResult> ApplyArrivalAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User user,
        Booking booking,
        Guid? previousHeldSpotId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(booking);

        var spotId = booking.AssignedSpotId
            ?? throw new InvalidOperationException($"Брони {booking.Id} не назначено место.");
        var spot = snapshot.FindSpot(spotId)
            ?? throw new InvalidOperationException($"Места {spotId} нет в снимке парковки.");
        var previous = spot.Status;
        Occupy(spot, user, scope.Now);

        var historyId = await history.RecordArrivalAsync(
            scope, snapshot.Parking.Id, spot, previous, booking.Id, user.Id, ct);
        PublishAfterCommit(scope, snapshot.Parking.Id, spot.Id);

        var holdReleased = previousHeldSpotId is { } heldSpotId && heldSpotId != spot.Id;
        holdReleased |= await RebalanceAsync(scope, snapshot, NoneDisplaced, RebalanceTrigger.ManualOccupy, ct);
        if (holdReleased)
            await ReleaseHoldAsync(scope, snapshot, ct);
        await RecheckConflictsAsync(scope, snapshot, [spot], ct);
        await questions.CloseStaleAsync(spot, scope.Now, ct);

        return new SpotChangeResult(historyId, [spot.Id]);
    }

    /// <inheritdoc />
    public async Task<SpotChangeResult> ApplyAdminAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User admin,
        Guid? actionId,
        AdminCorrectionDecision decision,
        User? assignee,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(admin);
        ArgumentNullException.ThrowIfNull(decision);

        var reason = decision.Reason
            ?? throw new InvalidOperationException("У действия администратора нет причины.");
        if (decision.Outcome == AdminCorrectionOutcome.ReleaseAll)
            return await ReleaseAllAsync(scope, snapshot, admin, decision, reason, ct);

        var eventKey = EventKeys.AdminAction(actionId
            ?? throw new InvalidOperationException("Действию администратора над местом нужен идентификатор."));
        var spot = SpotIn(snapshot, decision.SpotIds.Single());
        var previous = spot.Status;
        var owner = ParkingSnapshot.OccupantOf(spot);
        if (decision.Outcome == AdminCorrectionOutcome.AskOwner)
            return await AskOwnerAsync(scope, snapshot, admin, decision, spot, eventKey, ct);

        var affected = owner;
        var displaced = NoneDisplaced;
        switch (decision.Outcome)
        {
            case AdminCorrectionOutcome.Close:
                spot.SetActive(false);
                displaced = decision.DisplacedBookingIds.ToHashSet();
                break;
            case AdminCorrectionOutcome.Reopen:
                spot.SetActive(true);
                break;
            case AdminCorrectionOutcome.Assign:
                var recipient = assignee is not null && assignee.Id == decision.AssigneeId
                    ? assignee
                    : throw new InvalidOperationException("Назначению нужен получатель из решения.");
                spot.Occupy(recipient.Id, scope.Now, recipient.Tags);
                affected = recipient.Id;
                displaced = decision.DisplacedBookingIds.ToHashSet();
                break;
            case AdminCorrectionOutcome.Release:
                spot.Release(SingleOwner(decision), scope.Now);
                break;
            default:
                throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у действия администратора.");
        }

        var historyId = await history.RecordAdminAsync(
            scope,
            snapshot.Parking.Id,
            new AdminHistoryEvent(spot, previous, affected, reason, admin.Id, eventKey, ActionOf(decision)),
            ct);
        await notifications.AddForAdminCorrectionAsync(scope, decision, questionId: null, eventKey, historyId, ct);
        PublishAfterCommit(scope, snapshot.Parking.Id, spot.Id);

        await ApplyConsequencesAsync(scope, snapshot, new SpotChangeSet(
            [spot],
            admin.Id,
            decision.CompletedBookingIds,
            decision.CancelledBookingId,
            displaced,
            RebalanceTrigger.SpotStateChanged), ct);

        return new SpotChangeResult(historyId, [spot.Id]);
    }

    /// <inheritdoc />
    public async Task<SpotChangeResult> ApplyOwnerReplyAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User owner,
        AdminQuestion question,
        AdminCorrectionDecision decision,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(decision);

        var spot = SpotIn(snapshot, question.SpotId);
        switch (decision.Outcome)
        {
            case AdminCorrectionOutcome.OwnerDeclined:
                // «Нет»: занятие сохраняется, вида действия для истории нет; уведомление администратору отложено.
                question.Close(scope.Now, answer: false);
                return new SpotChangeResult(null, []);
            case AdminCorrectionOutcome.Release:
                break;
            default:
                throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у ответа владельца.");
        }

        var previous = spot.Status;
        spot.Release(owner.Id, scope.Now);
        question.Close(scope.Now, answer: true);
        var historyId = await history.RecordOwnerReplyAsync(
            scope, snapshot.Parking.Id, spot, previous, question.Id, owner.Id, ct);
        await notifications.AddForAdminCorrectionAsync(
            scope, decision, questionId: null, EventKeys.AdminReply(question.Id), historyId, ct);
        PublishAfterCommit(scope, snapshot.Parking.Id, spot.Id);

        await ApplyConsequencesAsync(scope, snapshot, new SpotChangeSet(
            [spot],
            owner.Id,
            decision.CompletedBookingIds,
            CancelledBookingId: null,
            NoneDisplaced,
            RebalanceTrigger.SpotStateChanged), ct);

        return new SpotChangeResult(historyId, [spot.Id]);
    }

    /// <inheritdoc />
    public async Task<SpotChangeResult> AskNightAsync(
        ScenarioScope scope,
        Guid parkingId,
        ParkingSpot spot,
        NightOccupancyDecision decision,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(spot);
        ArgumentNullException.ThrowIfNull(decision);
        if (decision.Outcome != NightOccupancyOutcome.MarkAndAsk || decision.SpotId != spot.Id)
            throw new InvalidOperationException($"Решение {decision.Outcome} не задаёт ночной вопрос месту {spot.Id}.");

        var occupancyVersion = spot.OccupiedAt
            ?? throw new InvalidOperationException($"Место {spot.Id} не занято: ночной проверки нет.");
        var questionId = OccupancyQuestionStore.NightQuestionId(spot.Id, occupancyVersion);
        var previous = spot.Status;
        spot.MarkQuestioned(decision.QuestionAt
            ?? throw new InvalidOperationException("У ночного вопроса нет момента вопроса."));
        var askKey = EventKeys.Night(spot.Id, decision.ParkingDay, occupancyVersion);
        var historyId = await history.RecordNightAsync(
            scope, parkingId, HistoryActionType.NightQuestioned, spot, previous, null, askKey, ct);
        await notifications.AddForNightCheckAsync(scope, decision, questionId, askKey, historyId, ct);

        if (spot.Status == previous)
            return new SpotChangeResult(historyId, []);

        PublishAfterCommit(scope, parkingId, spot.Id);
        return new SpotChangeResult(historyId, [spot.Id]);
    }

    /// <inheritdoc />
    public async Task<SpotChangeResult> ApplyNightAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        NightOccupancyDecision decision,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(decision);

        var spot = SpotIn(snapshot, decision.SpotId);
        var ownerId = decision.OwnerId
            ?? throw new InvalidOperationException($"В решении {decision.Outcome} нет владельца занятия.");
        var occupancyVersion = spot.OccupiedAt
            ?? throw new InvalidOperationException($"Место {spot.Id} не занято: ночной проверки нет.");
        var questionId = OccupancyQuestionStore.NightQuestionId(spot.Id, occupancyVersion);
        var replyKey = EventKeys.NightReply(questionId, decision.ParkingDay);
        var assignedBookingId = snapshot.Facts(spot).AssignedBookingId;
        var previous = spot.Status;

        Guid? historyId;
        switch (decision.Outcome)
        {
            case NightOccupancyOutcome.Confirm:
                spot.ConfirmNight(scope.Now, snapshot.Parking);
                historyId = await history.RecordNightAsync(
                    scope, snapshot.Parking.Id, HistoryActionType.NightConfirmed, spot, previous, ownerId, replyKey, ct);
                break;
            case NightOccupancyOutcome.Release:
                spot.Release(ownerId, scope.Now);
                historyId = await history.RecordNightAsync(
                    scope, snapshot.Parking.Id, HistoryActionType.SpotReleased, spot, previous, ownerId, replyKey, ct);
                await notifications.AddForNightCheckAsync(scope, decision, questionId: null, replyKey, historyId, ct);
                break;
            default:
                throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у ответа на ночной вопрос.");
        }

        if (spot.Status == previous)
            return new SpotChangeResult(historyId, []);

        PublishAfterCommit(scope, snapshot.Parking.Id, spot.Id);
        if (decision.Outcome == NightOccupancyOutcome.Release)
            await ApplyConsequencesAsync(scope, snapshot, new SpotChangeSet(
                [spot],
                ownerId,
                assignedBookingId is { } assignedId ? [assignedId] : [],
                CancelledBookingId: null,
                NoneDisplaced,
                RebalanceTrigger.SpotStateChanged), ct);

        return new SpotChangeResult(historyId, [spot.Id]);
    }

    /// <summary>
    /// Вопрос владельцу: место не меняется, пишется AdminCorrection со статусом до и после, сохраняется вопрос и уходит
    /// уведомление с вопросом. Вопрос о прежнем занятии, если он ещё открыт, закрывается без ответа. Последствий для
    /// броней и сигнала карты нет.
    /// </summary>
    private async Task<SpotChangeResult> AskOwnerAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User admin,
        AdminCorrectionDecision decision,
        ParkingSpot spot,
        string eventKey,
        CancellationToken ct)
    {
        await questions.CloseStaleAsync(spot, scope.Now, ct);
        var owner = ParkingSnapshot.OccupantOf(spot);
        var historyId = await history.RecordAdminAsync(
            scope,
            snapshot.Parking.Id,
            new AdminHistoryEvent(
                spot, spot.Status, owner, decision.Reason!, admin.Id, eventKey, AdminActionKind.Release),
            ct) ?? throw new InvalidOperationException("Вопрос владельцу нельзя задать без записи истории.");
        var question = await questions.OpenAdminAsync(scope, snapshot.Parking, spot, admin.Id, historyId, ct);
        await notifications.AddForAdminCorrectionAsync(scope, decision, question.Id, eventKey, historyId, ct);
        return new SpotChangeResult(historyId, []);
    }

    /// <summary>
    /// «Освободить все»: занятия снимаются со всех мест решения, на каждое место — своя запись AdminCorrection и
    /// уведомление владельцу со ссылкой на неё; назначенные брони завершаются; затем одно перераспределение.
    /// </summary>
    private async Task<SpotChangeResult> ReleaseAllAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        User admin,
        AdminCorrectionDecision decision,
        string reason,
        CancellationToken ct)
    {
        var eventKey = EventKeys.ReleaseAll(scope.OperationId);
        var released = new List<ParkingSpot>();
        foreach (var (spotId, ownerId) in decision.SpotIds.Zip(decision.RecipientIds))
        {
            var spot = SpotIn(snapshot, spotId);
            var previous = spot.Status;
            spot.Release(ownerId, scope.Now);
            var historyId = await history.RecordAdminAsync(
                scope,
                snapshot.Parking.Id,
                new AdminHistoryEvent(
                    spot, previous, ownerId, reason, admin.Id, eventKey, AdminActionKind.ReleaseWithoutAsking),
                ct);
            // Уведомление каждого владельца связано с записью о его месте, поэтому правила спрашиваются по одному месту.
            var ownSpotRelease = AdminCorrectionDecision.ReleaseAll([spotId], reason, [ownerId], []);
            await notifications.AddForAdminCorrectionAsync(
                scope, ownSpotRelease, questionId: null, eventKey, historyId, ct);
            PublishAfterCommit(scope, snapshot.Parking.Id, spot.Id);
            released.Add(spot);
        }

        if (released.Count > 0)
            await ApplyConsequencesAsync(scope, snapshot, new SpotChangeSet(
                released,
                admin.Id,
                decision.CompletedBookingIds,
                CancelledBookingId: null,
                NoneDisplaced,
                RebalanceTrigger.SpotStateChanged), ct);

        return new SpotChangeResult(null, released.Select(spot => spot.Id).ToArray());
    }

    /// <summary>
    /// Последствия изменения мест по порядку: назначенные брони освобождённых мест завершаются от имени инициатора;
    /// отменяется бронь действующего лица («Занял») или получателя назначения; применяются наступившие сроки ожидающих
    /// броней и брони перераспределяются по поводу; закрепления, снятые отменой или истечением, получает очередь;
    /// открытые конфликты мест перепроверяются; вопросы администратора о
    /// сменившемся занятии закрываются.
    /// </summary>
    private async Task ApplyConsequencesAsync(ScenarioScope scope, ParkingSnapshot snapshot, SpotChangeSet change, CancellationToken ct)
    {
        foreach (var bookingId in change.CompletedBookingIds)
            await CompleteAssignedAsync(scope, snapshot, bookingId, change.InitiatorId, ct);

        var holdReleased = change.CancelledBookingId is { } cancelledId
            && await CancelOwnBookingAsync(scope, snapshot, cancelledId, change.InitiatorId, ct);
        holdReleased |= await RebalanceAsync(scope, snapshot, change.Displaced, change.Trigger, ct);
        if (holdReleased)
            await ReleaseHoldAsync(scope, snapshot, ct);
        await RecheckConflictsAsync(scope, snapshot, change.Spots, ct);
        foreach (var spot in change.Spots)
            await questions.CloseStaleAsync(spot, scope.Now, ct);
    }

    /// <summary>
    /// Вид действия администратора над одним местом по решению правил: освобождение без вопроса даёт исход Release,
    /// освобождение с вопросом — вопрос владельцу.
    /// </summary>
    private static AdminActionKind ActionOf(AdminCorrectionDecision decision) => decision.Outcome switch
    {
        AdminCorrectionOutcome.Close => AdminActionKind.Close,
        AdminCorrectionOutcome.Reopen => AdminActionKind.Reopen,
        AdminCorrectionOutcome.Assign => AdminActionKind.Assign,
        AdminCorrectionOutcome.Release => AdminActionKind.ReleaseWithoutAsking,
        var outcome => throw new InvalidOperationException($"Решение {outcome} не бывает у действия над одним местом.")
    };

    private static Guid SingleOwner(AdminCorrectionDecision decision) =>
        decision.RecipientIds.Count == 1
            ? decision.RecipientIds[0]
            : throw new InvalidOperationException("Освобождение одного места должно называть одного владельца.");

    private static ParkingSpot SpotIn(ParkingSnapshot snapshot, Guid spotId) =>
        snapshot.FindSpot(spotId) ?? throw new InvalidOperationException($"Места {spotId} нет в снимке парковки.");

    /// <inheritdoc />
    public async Task ReleaseHoldAsync(ScenarioScope scope, ParkingSnapshot snapshot, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);

        // Истечение здесь само снимает закрепления: план ниже раздаёт и их.
        await lifecycle.ApplyDueDeadlinesAsync(scope, snapshot, ct);
        var plan = spotChangeRules.Rebalance(
            snapshot.BookingState(scope.Now), NoneDisplaced, RebalanceTrigger.HoldReleased, scope.Now);
        foreach (var decision in plan)
        {
            if (decision.Outcome != BookingRuleOutcome.Rehold)
                throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у повода HoldReleased.");

            BookingOf(snapshot, decision).HoldSpot(decision.SpotId!.Value);
        }
    }

    /// <inheritdoc />
    public async Task ApplyDueDeadlinesAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        Guid? exceptBookingId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);

        if (await lifecycle.ApplyDueDeadlinesAsync(scope, snapshot, ct, exceptBookingId))
            await ReleaseHoldAsync(scope, snapshot, ct);
    }

    /// <summary>Освобождено место назначенной брони: бронь завершается — это не отмена.</summary>
    private async Task CompleteAssignedAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        Guid bookingId,
        Guid initiatorId,
        CancellationToken ct)
    {
        var booking = BookingIn(snapshot, bookingId);
        var decision = spotChangeRules.OnSpotReleased(booking);
        switch (decision.Outcome)
        {
            case BookingRuleOutcome.Complete:
                await lifecycle.CompleteAsync(scope, snapshot.Parking, booking, decision, initiatorId, ct);
                break;
            case BookingRuleOutcome.NoChange:
                break;
            default:
                throw new InvalidOperationException($"Решение {decision.Outcome} не бывает при освобождении места.");
        }
    }

    /// <summary>
    /// «Занял» или назначение места отменяет бронь сотрудника без уведомления от имени <paramref name="initiatorId"/>
    /// (сотрудника или администратора); бронь, истёкшая к этому моменту, истекает. Возвращает <see langword="true"/>,
    /// если окончание брони сняло её скрытое закрепление.
    /// </summary>
    private async Task<bool> CancelOwnBookingAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        Guid bookingId,
        Guid initiatorId,
        CancellationToken ct)
    {
        var booking = BookingIn(snapshot, bookingId);
        var deadline = await lifecycle.GetStageDeadlineAsync(booking, scope.Now, ct);
        var decision = bookingRules.Cancel(
            booking, snapshot.BookingState(booking.CreatedAt), deadline.DueAt, scope.Now);
        return await lifecycle.ApplyCancelAsync(scope, snapshot.Parking, booking, deadline, decision, initiatorId, ct);
    }

    /// <summary>
    /// Применяет план перераспределения по поводу <paramref name="trigger"/>: новое закрепление, уход в виртуальную
    /// очередь без смены статуса, отмена «Мест нет» с уведомлением. Статус перенесённой брони не меняется и в историю
    /// не пишется. Сначала применяются наступившие сроки ожидающих броней (Р7): бронь с прошедшим сроком, в том числе
    /// вчерашняя после полуночи, истекает и в план не попадает. Вытесненная бронь прошедшего дня, которая всё же не
    /// истекла (её срок пропущен, потому что у неё нет задания срока), только теряет закрепление. Возвращает
    /// <see langword="true"/>, если истечение или отмена сняли скрытое закрепление.
    /// </summary>
    private async Task<bool> RebalanceAsync(
        ScenarioScope scope,
        ParkingSnapshot snapshot,
        IReadOnlySet<Guid> displaced,
        RebalanceTrigger trigger,
        CancellationToken ct)
    {
        var holdReleased = await lifecycle.ApplyDueDeadlinesAsync(scope, snapshot, ct);
        var state = snapshot.BookingState(scope.Now);
        var displacedToday = new HashSet<Guid>();
        foreach (var bookingId in displaced)
        {
            var booking = BookingIn(snapshot, bookingId);
            if (state.Waiting.Any(waiting => waiting.Booking.Id == bookingId))
                displacedToday.Add(bookingId);
            else if (booking.IsPendingArrival)
                // Бронь прошедшего дня без задания срока: место ей уже не нужно, закрепление просто снимается. Истёкшая
                // бронь закрепление уже сняла.
                booking.ReleaseHold();
        }

        var plan = spotChangeRules.Rebalance(state, displacedToday, trigger, scope.Now);
        foreach (var decision in plan)
        {
            var booking = BookingOf(snapshot, decision);
            switch (decision.Outcome)
            {
                case BookingRuleOutcome.Rehold:
                    booking.HoldSpot(decision.SpotId!.Value);
                    break;
                case BookingRuleOutcome.MoveToVirtual:
                    booking.ReleaseHold();
                    break;
                case BookingRuleOutcome.Cancel:
                    var deadline = await lifecycle.GetStageDeadlineAsync(booking, scope.Now, ct);
                    holdReleased |= await lifecycle.EndAsync(
                        scope, snapshot.Parking, booking, deadline, decision, initiatorId: null, ct);
                    break;
                default:
                    throw new InvalidOperationException($"Решение {decision.Outcome} не бывает у перераспределения.");
            }
        }

        return holdReleased;
    }

    private static Booking BookingOf(ParkingSnapshot snapshot, BookingDecision decision) =>
        BookingIn(snapshot, decision.BookingId!.Value);

    private static Booking BookingIn(ParkingSnapshot snapshot, Guid bookingId) =>
        snapshot.FindBooking(bookingId)
            ?? throw new InvalidOperationException($"Брони {bookingId} нет в снимке парковки.");

    private static HistoryActionType Occupy(ParkingSpot spot, User user, DateTimeOffset now)
    {
        spot.Occupy(user.Id, now, user.Tags);
        return HistoryActionType.SpotOccupied;
    }

    private static HistoryActionType Release(ParkingSpot spot, User user, DateTimeOffset now)
    {
        spot.Release(user.Id, now);
        return HistoryActionType.SpotReleased;
    }

    /// <summary>Отмечает место изменённым и регистрирует один сигнал карты на сценарий со всеми изменёнными местами.</summary>
    private void PublishAfterCommit(ScenarioScope scope, Guid parkingId, Guid spotId)
    {
        scope.AddChangedSpot(spotId);
        scope.AfterCommitOnce(MapSignalKey, ct => map.PublishAsync(parkingId, scope.ChangedSpotIds.ToArray(), ct));
    }
}
