using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Notifications;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Bookings;
using ParkMark.BusinessLogic.Tests.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Notifications;

/// <summary>
/// Проверяет формирование уведомлений через контракт <see cref="INotificationRules"/> по фактически применённому
/// исходу: по брони, ночной проверке, действию администратора и офлайн-конфликту.
/// </summary>
public sealed class NotificationRulesTests
{
    private const string EventKey = "event-42";
    private const string AlternativeAddress = "ул. Запасная, 7";

    /// <summary>Тестовая парковка живёт по московскому времени (UTC+3), чтобы срок в тексте был местным.</summary>
    private static readonly Models.Entity.Parking TestParking =
        new("Главная", "Europe/Moscow", AlternativeAddress, id: TestSpots.ParkingId);

    /// <summary>Действующих администраторов нет: уведомление об ответе владельца никому не уходит.</summary>
    private static readonly IReadOnlySet<Guid> NoAdmins = new HashSet<Guid>();

    private readonly INotificationRules _rules = BusinessLogicServices.Get<INotificationRules>();

    // ---------- Бронь ----------

    /// <summary>Проверяет, что предложение продления адресуется владельцу брони и содержит местный срок ответа.</summary>
    [Fact]
    public void ExtensionOfferNotifiesOwnerWithLocalReplyDeadline()
    {
        var owner = TestBookings.Employee();
        var booking = TestBookings.Offered(owner);
        var replyBy = new DateTimeOffset(2026, 12, 7, 14, 6, 0, TimeSpan.Zero);

        var notifications = _rules.ForBooking(booking, BookingDecision.OfferExtension(booking.Id, replyBy), TestParking, EventKey);

        var notification = Assert.Single(notifications);
        Assert.Equal(owner.Id, notification.RecipientId);
        Assert.Equal(NotificationType.BookingExtensionOffered, notification.Type);
        Assert.False(string.IsNullOrWhiteSpace(notification.Title));
        Assert.Contains("17:06", notification.Body);
        Assert.Null(notification.QuestionId);
    }

    /// <summary>
    /// Проверяет, что напоминание о сроке первого часа адресуется владельцу брони с местным временем срока и говорит,
    /// что в срок бронь можно будет продлить.
    /// </summary>
    [Fact]
    public void ReminderBeforeFirstDeadlineTellsLocalDeadlineAndExtension()
    {
        var owner = TestBookings.Employee();
        var booking = TestBookings.Waiting(owner);
        var dueAt = new DateTimeOffset(2026, 12, 7, 11, 0, 0, TimeSpan.Zero);

        var notifications = _rules.ForBooking(
            booking, BookingDecision.Remind(booking.Id, dueAt, extensionOfferFollows: true), TestParking, EventKey);

        var notification = Assert.Single(notifications);
        Assert.Equal(owner.Id, notification.RecipientId);
        Assert.Equal(NotificationType.BookingReminder, notification.Type);
        Assert.Equal("Бронь ждёт вас до 14:00", notification.Title);
        Assert.Contains("продлить", notification.Body);
        Assert.Null(notification.Reason);
        Assert.Contains(EventKey, notification.DedupKey);
    }

    /// <summary>Проверяет, что напоминание о сроке, после которого продления нет, говорит, что бронь истечёт.</summary>
    [Fact]
    public void ReminderBeforeFinalDeadlineTellsBookingWillExpire()
    {
        var owner = TestBookings.Employee();
        var booking = TestBookings.Extended(owner);
        var dueAt = new DateTimeOffset(2026, 12, 7, 12, 2, 0, TimeSpan.Zero);

        var notifications = _rules.ForBooking(
            booking, BookingDecision.Remind(booking.Id, dueAt, extensionOfferFollows: false), TestParking, EventKey);

        var notification = Assert.Single(notifications);
        Assert.Equal(NotificationType.BookingReminder, notification.Type);
        Assert.Equal("Бронь ждёт вас до 15:02", notification.Title);
        Assert.Contains("истечёт", notification.Body);
        Assert.DoesNotContain("продлить", notification.Body);
    }

    /// <summary>Проверяет, что отмена брони с причиной «Мест нет» сообщает владельцу альтернативный адрес.</summary>
    [Fact]
    public void CancellationForNoSpotsNotifiesOwnerWithAlternativeAddress()
    {
        var owner = TestBookings.Employee();
        var booking = TestBookings.Waiting(owner);

        var notifications = _rules.ForBooking(
            booking, BookingDecision.Cancel(booking.Id, BookingEndReason.NoSpots), TestParking, EventKey);

        var notification = Assert.Single(notifications);
        Assert.Equal(owner.Id, notification.RecipientId);
        Assert.Equal(NotificationType.BookingEnded, notification.Type);
        Assert.False(string.IsNullOrWhiteSpace(notification.Title));
        Assert.Contains(AlternativeAddress, notification.Body);
    }

    /// <summary>Проверяет, что истечение брони сообщает владельцу об окончании брони.</summary>
    [Fact]
    public void ExpiryNotifiesOwnerThatBookingEnded()
    {
        var owner = TestBookings.Employee();
        var booking = TestBookings.Offered(owner);

        var notifications = _rules.ForBooking(booking, BookingDecision.Expire(booking.Id), TestParking, EventKey);

        var notification = Assert.Single(notifications);
        Assert.Equal(owner.Id, notification.RecipientId);
        Assert.Equal(NotificationType.BookingEnded, notification.Type);
        Assert.False(string.IsNullOrWhiteSpace(notification.Title));
        Assert.False(string.IsNullOrWhiteSpace(notification.Body));
    }

    /// <summary>Исходы брони, которые сотрудник вызвал сам или которые видны только серверу.</summary>
    public static TheoryData<string> SilentBookingOutcomes() =>
    [
        "CreateHeld", "CreateVirtual", "Assign", "AlreadyAssigned", "Extend", "CancelByUser", "Rehold", "MoveToVirtual",
        "Complete", "Denied", "NoChange"
    ];

    /// <summary>
    /// Проверяет, что исходы, которые сотрудник вызвал сам (создание, прибытие, продление, своя отмена, завершение),
    /// серверные исходы перераспределения, отказ и «без изменений» уведомлений не дают.
    /// </summary>
    [Theory]
    [MemberData(nameof(SilentBookingOutcomes))]
    public void SelfInitiatedAndServerOnlyBookingOutcomesNotifyNobody(string outcome)
    {
        var booking = TestBookings.Waiting(TestBookings.Employee());
        var spotId = Guid.NewGuid();
        var change = outcome switch
        {
            "CreateHeld" => BookingDecision.CreateHeld(spotId, TestBookings.Now.AddHours(1)),
            "CreateVirtual" => BookingDecision.CreateVirtual(TestBookings.Now.AddHours(1)),
            "Assign" => BookingDecision.Assign(booking.Id, spotId),
            "AlreadyAssigned" => BookingDecision.AlreadyAssigned(booking.Id, spotId),
            "Extend" => BookingDecision.Extend(booking.Id, TestBookings.Now.AddHours(1)),
            "CancelByUser" => BookingDecision.Cancel(booking.Id, BookingEndReason.UserRequested),
            "Rehold" => BookingDecision.Rehold(booking.Id, spotId),
            "MoveToVirtual" => BookingDecision.MoveToVirtual(booking.Id),
            "Complete" => BookingDecision.Complete(booking.Id),
            "Denied" => BookingDecision.Denied(booking.Id, BookingRejection.InvalidState),
            "NoChange" => BookingDecision.NoChange(booking.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };

        var notifications = _rules.ForBooking(booking, change, TestParking, EventKey);

        Assert.Empty(notifications);
    }

    /// <summary>Проверяет, что решение о другой брони — несогласованные факты.</summary>
    [Fact]
    public void DecisionAboutAnotherBookingIsRejected()
    {
        var booking = TestBookings.Waiting(TestBookings.Employee());

        Assert.Throws<ArgumentException>(() =>
            _rules.ForBooking(booking, BookingDecision.Expire(Guid.NewGuid()), TestParking, EventKey));
    }

    /// <summary>Проверяет, что бронь другой парковки — несогласованные факты.</summary>
    [Fact]
    public void BookingOfAnotherParkingIsRejected()
    {
        var booking = TestBookings.Waiting(TestBookings.Employee());
        var otherParking = new Models.Entity.Parking("Другая", "Europe/Moscow", AlternativeAddress);

        Assert.Throws<ArgumentException>(() =>
            _rules.ForBooking(booking, BookingDecision.Expire(booking.Id), otherParking, EventKey));
    }

    // ---------- Ключ дедупликации ----------

    /// <summary>Проверяет, что повтор того же исхода с тем же ключом события даёт тот же ключ дедупликации.</summary>
    [Fact]
    public void RepeatedOutcomeGivesSameDedupKey()
    {
        var booking = TestBookings.Waiting(TestBookings.Employee());
        var change = BookingDecision.Expire(booking.Id);

        var first = Assert.Single(_rules.ForBooking(booking, change, TestParking, EventKey));
        var second = Assert.Single(_rules.ForBooking(booking, change, TestParking, EventKey));

        Assert.Equal(first.DedupKey, second.DedupKey);
    }

    /// <summary>Проверяет, что ключ дедупликации строится из ключа события: другое событие — другой ключ.</summary>
    [Fact]
    public void DedupKeyIsDerivedFromEventKey()
    {
        var booking = TestBookings.Waiting(TestBookings.Employee());
        var change = BookingDecision.Expire(booking.Id);

        var first = Assert.Single(_rules.ForBooking(booking, change, TestParking, "event-1"));
        var second = Assert.Single(_rules.ForBooking(booking, change, TestParking, "event-2"));

        Assert.Contains("event-1", first.DedupKey);
        Assert.Contains("event-2", second.DedupKey);
        Assert.NotEqual(first.DedupKey, second.DedupKey);
    }

    /// <summary>Проверяет, что без ключа события уведомление не формируется.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankEventKeyIsRejected(string eventKey)
    {
        var booking = TestBookings.Waiting(TestBookings.Employee());

        Assert.Throws<ArgumentException>(() =>
            _rules.ForBooking(booking, BookingDecision.Expire(booking.Id), TestParking, eventKey));
    }

    // ---------- Ночная проверка ----------

    /// <summary>Проверяет, что ночной вопрос адресуется владельцу занятия и ссылается на вопрос.</summary>
    [Fact]
    public void NightQuestionNotifiesOwnerWithQuestionId()
    {
        var ownerId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var change = NightOccupancyDecision.MarkAndAsk(Guid.NewGuid(), ownerId, TestSpots.NightDay, TestSpots.Midnight);

        var notifications = _rules.ForNightCheck(change, questionId, EventKey);

        var notification = Assert.Single(notifications);
        Assert.Equal(ownerId, notification.RecipientId);
        Assert.Equal(NotificationType.NightConfirmationRequested, notification.Type);
        Assert.Equal(questionId, notification.QuestionId);
        Assert.False(string.IsNullOrWhiteSpace(notification.Title));
        Assert.False(string.IsNullOrWhiteSpace(notification.Body));
        Assert.Contains(EventKey, notification.DedupKey);
    }

    /// <summary>Проверяет, что ночной вопрос без идентификатора вопроса не формируется.</summary>
    [Fact]
    public void NightQuestionWithoutQuestionIdIsRejected()
    {
        var change = NightOccupancyDecision.MarkAndAsk(Guid.NewGuid(), Guid.NewGuid(), TestSpots.NightDay, TestSpots.Midnight);

        Assert.Throws<ArgumentException>(() => _rules.ForNightCheck(change, null, EventKey));
        Assert.Throws<ArgumentException>(() => _rules.ForNightCheck(change, Guid.Empty, EventKey));
    }

    /// <summary>Проверяет, что ответ «уехал» сообщает владельцу об освобождении места.</summary>
    [Fact]
    public void NightReplyLeftNotifiesOwnerThatSpotWasReleased()
    {
        var ownerId = Guid.NewGuid();
        var change = NightOccupancyDecision.Release(Guid.NewGuid(), ownerId, TestSpots.NightDay);

        var notifications = _rules.ForNightCheck(change, Guid.NewGuid(), EventKey);

        var notification = Assert.Single(notifications);
        Assert.Equal(ownerId, notification.RecipientId);
        Assert.Equal(NotificationType.SpotReleased, notification.Type);
        Assert.Null(notification.QuestionId);
    }

    /// <summary>Проверяет, что ответ «ещё здесь», «без изменений» и отказ уведомлений не дают.</summary>
    [Fact]
    public void NightConfirmNoChangeAndDenialNotifyNobody()
    {
        var spotId = Guid.NewGuid();

        Assert.Empty(_rules.ForNightCheck(
            NightOccupancyDecision.Confirm(spotId, Guid.NewGuid(), TestSpots.NightDay), Guid.NewGuid(), EventKey));
        Assert.Empty(_rules.ForNightCheck(NightOccupancyDecision.NoChange(spotId, TestSpots.NightDay), null, EventKey));
        Assert.Empty(_rules.ForNightCheck(
            NightOccupancyDecision.Denied(spotId, TestSpots.NightDay, SpotRuleDenial.NotOwner), Guid.NewGuid(), EventKey));
    }

    // ---------- Действия администратора ----------

    /// <summary>Проверяет, что вопрос администратора адресуется владельцу занятия с причиной и ссылкой на вопрос.</summary>
    [Fact]
    public void AdminQuestionNotifiesOwnerWithReasonAndQuestionId()
    {
        var ownerId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var change = AdminCorrectionDecision.AskOwner(Guid.NewGuid(), "Машина мешает проезду", ownerId);

        var notifications = _rules.ForAdminCorrection(change, questionId, NoAdmins, EventKey);

        var notification = Assert.Single(notifications);
        Assert.Equal(ownerId, notification.RecipientId);
        Assert.Equal(NotificationType.MoveRequested, notification.Type);
        Assert.Equal(questionId, notification.QuestionId);
        Assert.Equal("Машина мешает проезду", notification.Reason);
        Assert.False(string.IsNullOrWhiteSpace(notification.Title));
        Assert.False(string.IsNullOrWhiteSpace(notification.Body));
    }

    /// <summary>Проверяет, что вопрос администратора без идентификатора вопроса не формируется.</summary>
    [Fact]
    public void AdminQuestionWithoutQuestionIdIsRejected()
    {
        var change = AdminCorrectionDecision.AskOwner(Guid.NewGuid(), "Причина", Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => _rules.ForAdminCorrection(change, null, NoAdmins, EventKey));
        Assert.Throws<ArgumentException>(() => _rules.ForAdminCorrection(change, Guid.Empty, NoAdmins, EventKey));
    }

    /// <summary>Проверяет, что освобождение места администратором без вопроса сообщает владельцу причину.</summary>
    [Fact]
    public void AdminReleaseNotifiesOwnerWithReason()
    {
        var ownerId = Guid.NewGuid();
        var change = AdminCorrectionDecision.Release(Guid.NewGuid(), "Ошибочная отметка", ownerId, []);

        var notifications = _rules.ForAdminCorrection(change, null, NoAdmins, EventKey);

        var notification = Assert.Single(notifications);
        Assert.Equal(ownerId, notification.RecipientId);
        Assert.Equal(NotificationType.SpotReleased, notification.Type);
        Assert.Equal("Ошибочная отметка", notification.Reason);
        Assert.Null(notification.QuestionId);
    }

    /// <summary>
    /// Проверяет, что ответ «уберу» сообщает владельцу об освобождении места, а задавшему вопрос администратору —
    /// ответ владельца.
    /// </summary>
    [Fact]
    public void OwnerWillMoveNotifiesOwnerAndAskingAdmin()
    {
        var ownerId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var change = AdminCorrectionDecision.OwnerWillMove(Guid.NewGuid(), ownerId, adminId, []);

        var admins = new HashSet<Guid> { adminId, Guid.NewGuid() };
        var notifications = _rules.ForAdminCorrection(change, null, admins, EventKey);

        Assert.Equal(2, notifications.Count);
        var owner = Assert.Single(notifications, notification => notification.RecipientId == ownerId);
        Assert.Equal(NotificationType.SpotReleased, owner.Type);
        var admin = Assert.Single(notifications, notification => notification.RecipientId == adminId);
        Assert.Equal(NotificationType.MoveAnswered, admin.Type);
        Assert.Equal("Владелец уберёт машину", admin.Title);
        Assert.Contains("уберёт машину", admin.Body);
        Assert.Contains("освобождено", admin.Body);
        Assert.Null(admin.Reason);
        Assert.Null(admin.QuestionId);
        Assert.NotEqual(owner.DedupKey, admin.DedupKey);
    }

    /// <summary>
    /// Проверяет, что ответ «нет» сообщает задавшему вопрос администратору, что место остаётся занятым.
    /// </summary>
    [Fact]
    public void OwnerDeclinedNotifiesAskingAdmin()
    {
        var adminId = Guid.NewGuid();
        var change = AdminCorrectionDecision.OwnerDeclined(Guid.NewGuid(), adminId);

        var notifications = _rules.ForAdminCorrection(change, null, new HashSet<Guid> { adminId }, EventKey);

        var admin = Assert.Single(notifications);
        Assert.Equal(adminId, admin.RecipientId);
        Assert.Equal(NotificationType.MoveAnswered, admin.Type);
        Assert.Equal("Владелец не уберёт машину", admin.Title);
        Assert.Contains("не уберёт машину", admin.Body);
        Assert.Contains("занятым", admin.Body);
        Assert.Contains(EventKey, admin.DedupKey);
    }

    /// <summary>
    /// Проверяет, что задавший вопрос, который больше не администратор (разжалован или удалён), об ответе не узнаёт:
    /// «уберу» сообщает только владельцу, «нет» — никому.
    /// </summary>
    [Fact]
    public void FormerAdminIsNotToldTheOwnersAnswer()
    {
        var ownerId = Guid.NewGuid();
        var formerAdminId = Guid.NewGuid();
        var otherAdmins = new HashSet<Guid> { Guid.NewGuid() };

        var willMove = _rules.ForAdminCorrection(
            AdminCorrectionDecision.OwnerWillMove(Guid.NewGuid(), ownerId, formerAdminId, []),
            null,
            otherAdmins,
            EventKey);
        var declined = _rules.ForAdminCorrection(
            AdminCorrectionDecision.OwnerDeclined(Guid.NewGuid(), formerAdminId), null, otherAdmins, EventKey);

        Assert.Equal(ownerId, Assert.Single(willMove).RecipientId);
        Assert.Empty(declined);
    }

    /// <summary>Проверяет, что «Освободить все» даёт по уведомлению каждому, чьё занятие снято, с причиной.</summary>
    [Fact]
    public void ReleaseAllNotifiesEveryoneWhoseOccupancyWasRemoved()
    {
        var recipients = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var spots = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var change = AdminCorrectionDecision.ReleaseAll(spots, "Уборка снега", recipients, []);

        var notifications = _rules.ForAdminCorrection(change, null, NoAdmins, EventKey);

        Assert.Equal(recipients.Order(), notifications.Select(notification => notification.RecipientId).Order());
        Assert.All(notifications, notification =>
        {
            Assert.Equal(NotificationType.SpotReleased, notification.Type);
            Assert.Equal("Уборка снега", notification.Reason);
            Assert.Contains(EventKey, notification.DedupKey);
        });
        Assert.Equal(recipients.Length, notifications.Select(notification => notification.DedupKey).Distinct().Count());
    }

    /// <summary>
    /// Проверяет, что закрытие, открытие, назначение, «без изменений» и отказ уведомлений не дают, даже когда
    /// администраторы есть.
    /// </summary>
    [Fact]
    public void OtherAdminOutcomesNotifyNobody()
    {
        var spotId = Guid.NewGuid();
        AdminCorrectionDecision[] changes =
        [
            AdminCorrectionDecision.Close(spotId, "Ремонт", [], reducesCapacity: true),
            AdminCorrectionDecision.Reopen(spotId, "Ремонт окончен"),
            AdminCorrectionDecision.Assign(spotId, "Гость", Guid.NewGuid(), [], null),
            AdminCorrectionDecision.NoChange(spotId),
            AdminCorrectionDecision.Denied([spotId], null, SpotRuleDenial.InvalidAction)
        ];

        var admins = new HashSet<Guid> { Guid.NewGuid() };

        Assert.All(changes, change => Assert.Empty(_rules.ForAdminCorrection(change, null, admins, EventKey)));
    }

    // ---------- Офлайн-конфликты ----------

    /// <summary>Проверяет, что открытие конфликта уведомляет каждого администратора.</summary>
    [Fact]
    public void OpenedConflictNotifiesEveryAdmin()
    {
        var admins = new HashSet<Guid> { Guid.NewGuid(), Guid.NewGuid() };
        var change = OfflineActionDecision.OpenConflict(SpotDecision.Denied(Guid.NewGuid(), SpotRuleDenial.Unavailable));

        var notifications = _rules.ForConflict(change, admins, EventKey);

        Assert.Equal(admins.Order(), notifications.Select(notification => notification.RecipientId).Order());
        Assert.All(notifications, notification =>
        {
            Assert.Equal(NotificationType.ConflictDetected, notification.Type);
            Assert.False(string.IsNullOrWhiteSpace(notification.Title));
            Assert.False(string.IsNullOrWhiteSpace(notification.Body));
            Assert.Contains(EventKey, notification.DedupKey);
        });
        Assert.Equal(admins.Count, notifications.Select(notification => notification.DedupKey).Distinct().Count());
    }

    /// <summary>Проверяет, что автоматическое разрешение конфликта уведомляет каждого администратора.</summary>
    [Fact]
    public void AutomaticallyResolvedConflictNotifiesEveryAdmin()
    {
        var admins = new HashSet<Guid> { Guid.NewGuid(), Guid.NewGuid() };
        var change = OfflineActionDecision.ResolveAutomatically(Guid.NewGuid(), SpotDecision.Release(Guid.NewGuid()));

        var notifications = _rules.ForConflict(change, admins, EventKey);

        Assert.Equal(admins.Order(), notifications.Select(notification => notification.RecipientId).Order());
        Assert.All(notifications, notification => Assert.Equal(NotificationType.ConflictResolved, notification.Type));
    }

    /// <summary>
    /// Проверяет, что ручное разрешение конфликта уведомляет всех администраторов, кроме разрешившего (Р10): вид — тот
    /// же, что у автоматического разрешения, ключ у каждого получателя свой и строится из ключа события конфликта.
    /// </summary>
    [Fact]
    public void ManuallyResolvedConflictNotifiesEveryAdminExceptResolver()
    {
        var resolver = Guid.NewGuid();
        var others = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var admins = new HashSet<Guid>(others) { resolver };
        var change = OfflineActionDecision.ResolveByAdmin(Guid.NewGuid(), resolver, "Разобрались", null);

        var notifications = _rules.ForConflict(change, admins, EventKey);

        Assert.Equal(others.Order(), notifications.Select(notification => notification.RecipientId));
        Assert.All(notifications, notification =>
        {
            Assert.Equal(NotificationType.ConflictResolved, notification.Type);
            Assert.False(string.IsNullOrWhiteSpace(notification.Title));
            Assert.False(string.IsNullOrWhiteSpace(notification.Body));
            Assert.Contains(EventKey, notification.DedupKey);
        });
        Assert.Equal(others.Length, notifications.Select(notification => notification.DedupKey).Distinct().Count());
    }

    /// <summary>Проверяет, что единственный администратор о собственном ручном разрешении уведомления не получает.</summary>
    [Fact]
    public void ManualResolutionByOnlyAdminNotifiesNobody()
    {
        var resolver = Guid.NewGuid();
        var change = OfflineActionDecision.ResolveByAdmin(Guid.NewGuid(), resolver, "Разобрались", null);

        Assert.Empty(_rules.ForConflict(change, new HashSet<Guid> { resolver }, EventKey));
    }

    /// <summary>
    /// Проверяет, что повтор ручного разрешения с тем же ключом события даёт тем же получателям те же ключи
    /// дедупликации.
    /// </summary>
    [Fact]
    public void ManualResolutionRepeatGivesSameKeys()
    {
        var resolver = Guid.NewGuid();
        var admins = new HashSet<Guid> { resolver, Guid.NewGuid(), Guid.NewGuid() };
        var change = OfflineActionDecision.ResolveByAdmin(Guid.NewGuid(), resolver, "Разобрались", null);

        var first = _rules.ForConflict(change, admins, EventKey);
        var second = _rules.ForConflict(change, admins, EventKey);

        Assert.Equal(
            first.Select(notification => (notification.RecipientId, notification.DedupKey)),
            second.Select(notification => (notification.RecipientId, notification.DedupKey)));
    }

    /// <summary>
    /// Проверяет, что принятое действие, конфликт, оставшийся открытым, и отказ уведомлений администраторам не дают.
    /// </summary>
    [Fact]
    public void OtherOfflineOutcomesNotifyNobody()
    {
        var admins = new HashSet<Guid> { Guid.NewGuid() };
        OfflineActionDecision[] changes =
        [
            OfflineActionDecision.Apply(SpotDecision.Release(Guid.NewGuid())),
            OfflineActionDecision.KeepOpen(Guid.NewGuid(), null),
            OfflineActionDecision.Rejected(OfflineRuleDenial.NotPermitted)
        ];

        Assert.All(changes, change => Assert.Empty(_rules.ForConflict(change, admins, EventKey)));
    }

    /// <summary>Проверяет, что без администраторов конфликт уведомлений не даёт.</summary>
    [Fact]
    public void ConflictWithoutAdminsNotifiesNobody()
    {
        var change = OfflineActionDecision.OpenConflict(SpotDecision.Denied(Guid.NewGuid(), SpotRuleDenial.Unavailable));

        Assert.Empty(_rules.ForConflict(change, new HashSet<Guid>(), EventKey));
    }
}
