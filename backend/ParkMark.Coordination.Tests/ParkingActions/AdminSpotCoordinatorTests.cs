using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.ParkingActions;

/// <summary>
/// Проверяет действия администратора над местом <see cref="IAdminSpotCoordinator"/>: закрытие и открытие,
/// освобождение без вопроса, назначение, «Освободить все», общие отказы и ответ на действие. Вопрос владельцу и ответ
/// на него — в части Questions.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed partial class AdminSpotCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = CoordinationTestHost.StartTime;

    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>
    /// Проверяет закрытие открытого места: ответ — место после действия (закрыто, недоступно) и ссылка на запись
    /// AdminCorrection от имени администратора со статусами до и после и причиной; вопрос владельцу не уходил; на карте
    /// место закрыто; ушёл сигнал «карта изменилась».
    /// </summary>
    [Fact]
    public async Task ClosingOpenSpotClosesItAndRecordsAdminCorrection()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        _host.SetTime(Start.AddMinutes(5));

        var result = await _host.CloseSpotAsync(admin.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(spotId, result.Data!.Spot.Id);
        Assert.Equal(SpotStatus.Unavailable, result.Data.Spot.Status);
        Assert.False(result.Data.Spot.IsActive);
        Assert.False(result.Data.OwnerNotified);
        var entry = await _host.GetHistoryEntryAsync(result.Data.HistoryId);
        Assert.Equal(HistoryActionType.AdminCorrection, entry.ActionType);
        Assert.Equal(HistoryStatus.Succeeded, entry.Status);
        Assert.Equal(_host.ParkingId, entry.ParkingId);
        Assert.Equal(admin.Id, entry.InitiatorUserId);
        Assert.Equal(Start.AddMinutes(5), entry.CreatedAt);
        Assert.Equal(spotId, entry.AdminDetails!.SpotId);
        Assert.Equal(SpotStatus.Free, entry.AdminDetails.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Unavailable, entry.AdminDetails.NewSpotStatus);
        Assert.Null(entry.AdminDetails.AffectedUserId);
        Assert.Equal(TestAdminActions.Reason, entry.AdminDetails.Reason);
        var seen = await _host.GetSpotAsync(user.Id, spotId);
        Assert.False(seen.IsActive);
        Assert.False(seen.AvailableForMe);
        Assert.Equal(spotId, Assert.Single(_host.MapUpdates.Updates).SpotIds.Single());
    }

    /// <summary>
    /// Проверяет, что занятое место закрывается без освобождения: занятие и его владелец остаются, владелец не
    /// уведомлён — и в ответе тоже, затронутым в истории указан он.
    /// </summary>
    [Fact]
    public async Task ClosingOccupiedSpotKeepsOccupancy()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(occupant.Id);
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);

        var result = await _host.CloseSpotAsync(admin.Id, spotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Occupied, result.Data!.Spot.Status);
        Assert.False(result.Data.Spot.IsActive);
        Assert.Equal(occupant.Id, result.Data.Spot.Occupant?.UserId);
        Assert.False(result.Data.OwnerNotified);
        var seen = await _host.GetSpotAsync(occupant.Id, spotId);
        Assert.True(seen.IsMine);
        Assert.False(seen.IsActive);
        Assert.Empty(await _host.NotificationsOfAsync(occupant.Id));
        Assert.Empty(_host.PushesTo(occupant.Id));
        var details = (await _host.GetHistoryEntryAsync(result.Data.HistoryId)).AdminDetails!;
        Assert.Equal(SpotStatus.Occupied, details.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Occupied, details.NewSpotStatus);
        Assert.Equal(occupant.Id, details.AffectedUserId);
    }

    /// <summary>
    /// Проверяет, что закрытие места со скрытым закреплением вытесняет его: бронь получает другое свободное место без
    /// смены статуса и без записи в историю, представление брони показывает новое место, поэтому следующая бронь уходит
    /// в виртуальную очередь.
    /// </summary>
    [Fact]
    public async Task ClosingHeldSpotMovesHoldToAnotherSpot()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var holder = await _host.RegisterAsync("EMP001");
        var newcomer = await _host.RegisterAsync("EMP002");
        var heldSpotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(holder.Id);
        var otherSpotId = await _host.AddSpotAsync();

        var result = await _host.CloseSpotAsync(admin.Id, heldSpotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var current = await _host.GetCurrentBookingAsync(holder.Id);
        Assert.Equal(booking with { HeldSpot = null }, current! with { HeldSpot = null });
        Assert.Equal(otherSpotId, current.HeldSpot!.SpotId);
        Assert.Single(await _host.GetBookingHistoryAsync(booking.Id));
        Assert.True((await _host.CreateAcceptedBookingAsync(newcomer.Id)).IsVirtual);
    }

    /// <summary>
    /// Проверяет, что закрытие последнего подходящего места отменяет бронь «Мест нет»: у её владельца вместимость
    /// стала 0, он получает уведомление.
    /// </summary>
    [Fact]
    public async Task ClosingLastSpotCancelsBookingWithNoSpots()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var holder = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(holder.Id);

        await _host.CloseSpotAsync(admin.Id, spotId);

        Assert.Null(await _host.GetCurrentBookingAsync(holder.Id));
        Assert.Equal(HistoryActionType.BookingCancelled, (await _host.GetBookingHistoryAsync(booking.Id))[^1].ActionType);
        var notification = await _host.SingleNotificationOfAsync(holder.Id);
        Assert.Equal(NotificationType.BookingEnded, notification.Type);
        Assert.Equal("Мест нет", notification.Reason);
    }

    /// <summary>Проверяет, что повторное закрытие закрытого места — <c>transition_not_allowed</c> без новой записи.</summary>
    [Fact]
    public async Task ClosingClosedSpotIsRefusedAsTransitionNotAllowed()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var spotId = await _host.AddSpotAsync();
        await _host.CloseSpotAsync(admin.Id, spotId);

        var result = await _host.CloseSpotAsync(admin.Id, spotId);

        Assert.Equal(CoordinationErrorCodes.TransitionNotAllowed, result.Error?.Code);
        Assert.Single(await _host.GetAdminHistoryAsync());
    }

    /// <summary>
    /// Проверяет, что открытие закрытого места возвращает его во вместимость и продвигает виртуальную очередь:
    /// бронь, ушедшая в очередь при закрытии, снова получает закрепление.
    /// </summary>
    [Fact]
    public async Task ReopeningClosedSpotReturnsItToCapacityAndPromotesQueue()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var first = await _host.RegisterAsync("EMP001");
        var second = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(first.Id);
        var secondSpotId = await _host.AddSpotAsync();
        await _host.CreateAcceptedBookingAsync(second.Id);
        await _host.CloseSpotAsync(admin.Id, secondSpotId);
        Assert.True((await _host.GetCurrentBookingAsync(second.Id))!.IsVirtual);
        _host.SetTime(Start.AddMinutes(10));

        var result = await _host.ReopenSpotAsync(admin.Id, secondSpotId);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Free, result.Data!.Spot.Status);
        Assert.True(result.Data.Spot.IsActive);
        Assert.False((await _host.GetCurrentBookingAsync(second.Id))!.IsVirtual);
        var details = (await _host.GetHistoryEntryAsync(result.Data.HistoryId)).AdminDetails!;
        Assert.Equal(SpotStatus.Unavailable, details.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Free, details.NewSpotStatus);
    }

    /// <summary>Проверяет, что открытие открытого места — <c>transition_not_allowed</c>.</summary>
    [Fact]
    public async Task ReopeningOpenSpotIsRefusedAsTransitionNotAllowed()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var spotId = await _host.AddSpotAsync();

        var result = await _host.ReopenSpotAsync(admin.Id, spotId);

        Assert.Equal(CoordinationErrorCodes.TransitionNotAllowed, result.Error?.Code);
        Assert.Empty(await _host.GetAdminHistoryAsync());
    }

    /// <summary>
    /// Проверяет освобождение без вопроса: занятие снято сразу, владелец получает уведомление «Место освобождено» с
    /// причиной и ссылкой на место, push уходит, и ответ говорит, что владелец уведомлён (ВР13); в истории затронут
    /// прежний владелец.
    /// </summary>
    [Fact]
    public async Task ReleasingWithoutAskingFreesSpotAndNotifiesOwner()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        await _host.AddPushSubscriptionAsync(occupant.Id);
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);
        _host.SetTime(Start.AddMinutes(30));

        var result = await _host.AdminReleaseSpotAsync(admin.Id, spotId, doNotAskOwner: true);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Free, result.Data!.Spot.Status);
        Assert.Null(result.Data.Spot.Occupant);
        Assert.True(result.Data.OwnerNotified);
        Assert.False((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        var notification = await _host.SingleNotificationOfAsync(occupant.Id);
        Assert.Equal(NotificationType.SpotReleased, notification.Type);
        Assert.Equal(TestAdminActions.Reason, notification.Reason);
        Assert.Equal(spotId, notification.Spot?.SpotId);
        await _host.ProcessDueRetriesAsync();
        Assert.Equal(NotificationType.SpotReleased, Assert.Single(_host.PushesTo(occupant.Id)).Message.Type);
        var details = (await _host.GetHistoryEntryAsync(result.Data.HistoryId)).AdminDetails!;
        Assert.Equal(SpotStatus.Occupied, details.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Free, details.NewSpotStatus);
        Assert.Equal(occupant.Id, details.AffectedUserId);
    }

    /// <summary>
    /// Проверяет, что освобождение без вопроса завершает назначенную бронь места от имени администратора: в истории
    /// брони BookingCompleted (Assigned → Completed).
    /// </summary>
    [Fact]
    public async Task ReleasingWithoutAskingCompletesAssignedBooking()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var user = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(user.Id);
        await _host.ArriveAsync(user.Id, booking.Id);
        _host.SetTime(Start.AddMinutes(40));

        await _host.AdminReleaseSpotAsync(admin.Id, spotId, doNotAskOwner: true);

        var completed = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCompleted, completed.ActionType);
        Assert.Equal(admin.Id, completed.InitiatorUserId);
        Assert.Equal(Start.AddMinutes(40), completed.CreatedAt);
        Assert.Equal(BookingStatus.Assigned, completed.BookingDetails!.PreviousStatus);
        Assert.Equal(BookingStatus.Completed, completed.BookingDetails.NewStatus);
    }

    /// <summary>Проверяет, что освободить свободное место нельзя ни с вопросом, ни без: <c>transition_not_allowed</c>.</summary>
    [Fact]
    public async Task ReleasingFreeSpotIsRefusedAsTransitionNotAllowed()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var spotId = await _host.AddSpotAsync();

        var withoutAsking = await _host.AdminReleaseSpotAsync(admin.Id, spotId, doNotAskOwner: true);
        var withQuestion = await _host.AdminReleaseSpotAsync(admin.Id, spotId);

        Assert.Equal(CoordinationErrorCodes.TransitionNotAllowed, withoutAsking.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.TransitionNotAllowed, withQuestion.Error?.Code);
    }

    /// <summary>
    /// Проверяет назначение места сотруднику: место занято получателем — это видно на его карте и в ответе
    /// администратору; в записи истории затронутым указан получатель, инициатор — администратор.
    /// </summary>
    [Fact]
    public async Task AssigningSpotToEmployeeOccupiesItForRecipient()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var recipient = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        _host.SetTime(Start.AddMinutes(3));

        var result = await _host.AssignSpotAsync(admin.Id, spotId, recipient.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(SpotStatus.Occupied, result.Data!.Spot.Status);
        Assert.False(result.Data.Spot.IsMine);
        Assert.Equal(recipient.Id, result.Data.Spot.Occupant?.UserId);
        Assert.Equal(Start.AddMinutes(3), result.Data.Spot.Occupant?.OccupiedAt);
        Assert.False(result.Data.OwnerNotified);
        Assert.True((await _host.GetSpotAsync(recipient.Id, spotId)).IsMine);
        var entry = await _host.GetHistoryEntryAsync(result.Data.HistoryId);
        Assert.Equal(admin.Id, entry.InitiatorUserId);
        Assert.Equal(recipient.Id, entry.AdminDetails!.AffectedUserId);
        Assert.Equal(SpotStatus.Free, entry.AdminDetails.PreviousSpotStatus);
        Assert.Equal(SpotStatus.Occupied, entry.AdminDetails.NewSpotStatus);
    }

    /// <summary>Проверяет, что без получателя администратор назначает место себе.</summary>
    [Fact]
    public async Task AssigningSpotWithoutRecipientAssignsItToAdmin()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var spotId = await _host.AddSpotAsync();

        var result = await _host.AssignSpotAsync(admin.Id, spotId, targetUserId: null);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.True(result.Data!.Spot.IsMine);
        Assert.Equal(admin.Id, (await _host.GetHistoryEntryAsync(result.Data.HistoryId)).AdminDetails!.AffectedUserId);
    }

    /// <summary>
    /// Проверяет, что назначение отменяет бронь получателя от имени администратора, а её освободившееся закрепление
    /// получает бронь из виртуальной очереди.
    /// </summary>
    [Fact]
    public async Task AssigningSpotCancelsRecipientBooking()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var recipient = await _host.RegisterAsync("EMP001");
        var queued = await _host.RegisterAsync("EMP002");
        await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(recipient.Id);
        Assert.True((await _host.CreateAcceptedBookingAsync(queued.Id)).IsVirtual);
        var spotId = await _host.AddSpotAsync();
        Assert.True((await _host.GetCurrentBookingAsync(queued.Id))!.IsVirtual);
        _host.SetTime(Start.AddMinutes(10));

        var result = await _host.AssignSpotAsync(admin.Id, spotId, recipient.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Null(await _host.GetCurrentBookingAsync(recipient.Id));
        var cancelled = (await _host.GetBookingHistoryAsync(booking.Id))[^1];
        Assert.Equal(HistoryActionType.BookingCancelled, cancelled.ActionType);
        Assert.Equal(admin.Id, cancelled.InitiatorUserId);
        Assert.False((await _host.GetCurrentBookingAsync(queued.Id))!.IsVirtual);
    }

    /// <summary>
    /// Проверяет, что назначение места с чужим скрытым закреплением вытесняет его: та бронь получает другое свободное
    /// место без смены статуса, и представление брони показывает это место.
    /// </summary>
    [Fact]
    public async Task AssigningHeldSpotDisplacesOtherHold()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var holder = await _host.RegisterAsync("EMP001");
        var recipient = await _host.RegisterAsync("EMP002");
        var newcomer = await _host.RegisterAsync("EMP003");
        var heldSpotId = await _host.AddSpotAsync();
        var booking = await _host.CreateAcceptedBookingAsync(holder.Id);
        var otherSpotId = await _host.AddSpotAsync();

        var result = await _host.AssignSpotAsync(admin.Id, heldSpotId, recipient.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        var current = await _host.GetCurrentBookingAsync(holder.Id);
        Assert.Equal(booking with { HeldSpot = null }, current! with { HeldSpot = null });
        Assert.Equal(otherSpotId, current.HeldSpot!.SpotId);
        Assert.True((await _host.CreateAcceptedBookingAsync(newcomer.Id)).IsVirtual);
    }

    /// <summary>Проверяет, что получателю, который уже занимает место, назначить второе нельзя.</summary>
    [Fact]
    public async Task AssigningSpotToRecipientWhoAlreadyOccupiesIsRefused()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var recipient = await _host.RegisterAsync("EMP001");
        var occupiedId = await _host.AddSpotAsync();
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(recipient.Id, occupiedId);

        var result = await _host.AssignSpotAsync(admin.Id, spotId, recipient.Id);

        Assert.Equal(CoordinationErrorCodes.TransitionNotAllowed, result.Error?.Code);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(recipient.Id, spotId)).Status);
    }

    /// <summary>Проверяет, что занятое место назначить нельзя: <c>transition_not_allowed</c>.</summary>
    [Fact]
    public async Task AssigningOccupiedSpotIsRefused()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var recipient = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);

        var result = await _host.AssignSpotAsync(admin.Id, spotId, recipient.Id);

        Assert.Equal(CoordinationErrorCodes.TransitionNotAllowed, result.Error?.Code);
    }

    /// <summary>Проверяет, что место для людей с инвалидностью не назначается получателю без метки: <c>spot_not_allowed</c>.</summary>
    [Fact]
    public async Task AssigningDisabilitySpotToRecipientWithoutTagIsRefused()
    {
        var spot = new ParkingSpot("A1", [SpotTag.Invalid]);
        await using var host = await CoordinationTestHost.StartAsync(database, initialSpots: [spot]);
        var admin = await host.RegisterAsync("ADM001");
        var recipient = await host.RegisterAsync("EMP001");

        var result = await host.AssignSpotAsync(admin.Id, spot.Id, recipient.Id);

        Assert.Equal(CoordinationErrorCodes.SpotNotAllowed, result.Error?.Code);
    }

    /// <summary>Проверяет, что назначение несуществующему получателю — <c>user_not_found</c>.</summary>
    [Fact]
    public async Task AssigningSpotToUnknownRecipientIsRefused()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var spotId = await _host.AddSpotAsync();

        var result = await _host.AssignSpotAsync(admin.Id, spotId, Guid.NewGuid());

        Assert.Equal(CoordinationErrorCodes.UserNotFound, result.Error?.Code);
    }

    /// <summary>
    /// Проверяет «Освободить все»: занятия сняты со всех занятых мест, каждый, чьё занятие снято, получил уведомление,
    /// назначенная бронь завершена, ожидающая бронь не тронута; ответ — число освобождённых мест; на каждое место —
    /// запись AdminCorrection; один сигнал карты.
    /// </summary>
    [Fact]
    public async Task ReleasingAllFreesEveryOccupiedSpot()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var arrived = await _host.RegisterAsync("EMP002");
        var waiting = await _host.RegisterAsync("EMP003");
        var occupiedId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, occupiedId);
        var assignedSpotId = await _host.AddSpotAsync();
        var assigned = await _host.CreateAcceptedBookingAsync(arrived.Id);
        await _host.ArriveAsync(arrived.Id, assigned.Id);
        await _host.AddSpotAsync();
        var pending = await _host.CreateAcceptedBookingAsync(waiting.Id);
        var signalsBefore = _host.MapUpdates.Updates.Count;
        _host.SetTime(Start.AddMinutes(15));

        var result = await _host.ReleaseAllAsync(admin.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, result.Data!.ReleasedCount);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(admin.Id, occupiedId)).Status);
        Assert.Equal(SpotStatus.Free, (await _host.GetSpotAsync(admin.Id, assignedSpotId)).Status);
        foreach (var released in new[] { occupant.Id, arrived.Id })
        {
            var notification = await _host.SingleNotificationOfAsync(released);
            Assert.Equal(NotificationType.SpotReleased, notification.Type);
            Assert.Equal(TestAdminActions.Reason, notification.Reason);
        }

        Assert.Equal(occupiedId, (await _host.SingleNotificationOfAsync(occupant.Id)).Spot?.SpotId);
        Assert.Equal(assignedSpotId, (await _host.SingleNotificationOfAsync(arrived.Id)).Spot?.SpotId);
        Assert.Equal(HistoryActionType.BookingCompleted, (await _host.GetBookingHistoryAsync(assigned.Id))[^1].ActionType);
        Assert.Equal(pending, await _host.GetCurrentBookingAsync(waiting.Id));
        var corrections = await _host.GetAdminHistoryAsync();
        Assert.Equal(2, corrections.Count);
        Assert.All(corrections, entry => Assert.Equal(admin.Id, entry.InitiatorUserId));
        Assert.Equal(
            new[] { occupant.Id, arrived.Id }.Order(),
            corrections.Select(entry => entry.AdminDetails!.AffectedUserId!.Value).Order());
        var signal = Assert.Single(_host.MapUpdates.Updates.Skip(signalsBefore));
        Assert.Equal(new[] { occupiedId, assignedSpotId }.Order(), signal.SpotIds.Order());
    }

    /// <summary>Проверяет, что «Освободить все» без занятых мест — успех с нулём освобождённых.</summary>
    [Fact]
    public async Task ReleasingAllWithoutOccupiedSpotsReleasesNothing()
    {
        var admin = await _host.RegisterAsync("ADM001");
        await _host.AddSpotAsync();

        var result = await _host.ReleaseAllAsync(admin.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(0, result.Data!.ReleasedCount);
        Assert.Empty(await _host.GetAdminHistoryAsync());
    }

    /// <summary>
    /// Проверяет, что сотрудник без роли администратора получает <c>forbidden</c> на каждое действие, и место не
    /// меняется.
    /// </summary>
    [Fact]
    public async Task NonAdminIsForbiddenEveryAction()
    {
        var user = await _host.RegisterAsync("EMP001");
        var occupant = await _host.RegisterAsync("EMP002");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);

        var results = new[]
        {
            (await _host.CloseSpotAsync(user.Id, spotId)).Error,
            (await _host.ReopenSpotAsync(user.Id, spotId)).Error,
            (await _host.AdminReleaseSpotAsync(user.Id, spotId)).Error,
            (await _host.AdminReleaseSpotAsync(user.Id, spotId, doNotAskOwner: true)).Error,
            (await _host.AssignSpotAsync(user.Id, spotId, user.Id)).Error,
            (await _host.ReleaseAllAsync(user.Id)).Error
        };

        Assert.All(results, error => Assert.Equal(CoordinationErrorCodes.Forbidden, error?.Code));
        var spot = await _host.GetSpotAsync(occupant.Id, spotId);
        Assert.True(spot.IsMine);
        Assert.True(spot.IsActive);
        Assert.Empty(await _host.GetAdminHistoryAsync());
        Assert.Empty(await _host.NotificationsOfAsync(occupant.Id));
    }

    /// <summary>Проверяет, что действие над местом, которого нет на парковке, — <c>spot_not_found</c>.</summary>
    [Fact]
    public async Task ActionOnUnknownSpotIsRefusedAsSpotNotFound()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var unknown = Guid.NewGuid();

        var results = new[]
        {
            (await _host.CloseSpotAsync(admin.Id, unknown)).Error,
            (await _host.ReopenSpotAsync(admin.Id, unknown)).Error,
            (await _host.AdminReleaseSpotAsync(admin.Id, unknown)).Error,
            (await _host.AssignSpotAsync(admin.Id, unknown, admin.Id)).Error
        };

        Assert.All(results, error => Assert.Equal(CoordinationErrorCodes.SpotNotFound, error?.Code));
    }

    /// <summary>Проверяет, что действие без причины — <c>validation_failed</c>, и ничего не меняется.</summary>
    [Fact]
    public async Task ActionWithoutReasonIsRefusedAsValidationFailed()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.RegisterAsync("EMP001");
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Id, spotId);

        var results = new[]
        {
            (await _host.CloseSpotAsync(admin.Id, spotId, reason: " ")).Error,
            (await _host.AdminReleaseSpotAsync(admin.Id, spotId, doNotAskOwner: true, reason: "")).Error,
            (await _host.ReleaseAllAsync(admin.Id, reason: "  ")).Error
        };

        Assert.All(results, error => Assert.Equal(CoordinationErrorCodes.ValidationFailed, error?.Code));
        Assert.True((await _host.GetSpotAsync(occupant.Id, spotId)).IsMine);
        Assert.Empty(await _host.GetAdminHistoryAsync());
    }

    /// <summary>Проверяет, что в ответе администратору место показано с тем, кто его занимает.</summary>
    [Fact]
    public async Task ActionResponseShowsSpotAsAdminSeesIt()
    {
        var admin = await _host.RegisterAsync("ADM001");
        var occupant = await _host.CallAsync<IAccountCoordinator, ScenarioResult<ProfileView>>(accounts =>
            accounts.RegisterAsync(
                new RegisterCommand("EMP001", TestAccounts.Password, "Иван", "Петров", "Сергеевич"),
                CancellationToken.None));
        var spotId = await _host.AddSpotAsync();
        await _host.OccupyAsync(occupant.Data!.Id, spotId);

        var result = await _host.CloseSpotAsync(admin.Id, spotId);

        Assert.Equal(
            new OccupantView(occupant.Data.Id, "EMP001", "Петров Иван Сергеевич", Start),
            result.Data!.Spot.Occupant);
        Assert.Equal("1-1", result.Data.Spot.Number);
    }
}
