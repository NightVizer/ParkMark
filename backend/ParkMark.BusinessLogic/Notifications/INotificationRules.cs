using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Offline;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Notifications;

/// <summary>
/// Внешний контракт уведомлений: по фактически применённому исходу готовит получателей и содержимое уведомлений.
/// Потребитель — координация уведомлений; она сохраняет уведомления и ведёт отправку, повтор доставки решает
/// <see cref="IDeliveryRetryRules"/>. Исход без уведомлений даёт пустой список. Ключ дедупликации каждого уведомления
/// строится из ключа события <c>eventKey</c>, вида уведомления и получателя, поэтому повтор того же исхода с тем же
/// ключом события даёт те же ключи. Пустой ключ события и несогласованные факты — <see cref="ArgumentException"/>.
/// </summary>
public interface INotificationRules
{
    /// <summary>
    /// Сообщения владельцу брони: напоминание о сроке ожидания (<see cref="BookingRuleOutcome.Remind"/>) и предложение
    /// продления со сроком в местном времени парковки, окончание брони
    /// при истечении и при отмене с причиной «Мест нет» (с альтернативным адресом парковки). Исходы, которые сотрудник
    /// вызвал сам (создание, прибытие, продление, своя отмена, завершение), и серверные исходы перераспределения
    /// уведомлений не дают. Решение о другой брони и бронь другой парковки — <see cref="ArgumentException"/>.
    /// </summary>
    /// <param name="booking">Бронь, к которой применён исход; получатель — её владелец.</param>
    /// <param name="change">Фактически применённое решение по брони.</param>
    /// <param name="parking">Парковка брони: альтернативный адрес и часовой пояс для срока ответа.</param>
    /// <param name="eventKey">Ключ события, по которому применён исход.</param>
    IReadOnlyList<NotificationDecision> ForBooking(
        Booking booking, BookingDecision change, Models.Entity.Parking parking, string eventKey);

    /// <summary>
    /// Ночной вопрос владельцу занятия (<see cref="NightOccupancyOutcome.MarkAndAsk"/>) со ссылкой на вопрос и итог
    /// ответа «уехал» (<see cref="NightOccupancyOutcome.Release"/>). «Ещё здесь», «без изменений» и отказ уведомлений
    /// не дают. Ночной вопрос без идентификатора вопроса — <see cref="ArgumentException"/>.
    /// </summary>
    /// <param name="change">Фактически применённое решение ночной проверки или ответа на ночной вопрос.</param>
    /// <param name="questionId">Вопрос владельцу; обязателен для <see cref="NightOccupancyOutcome.MarkAndAsk"/>.</param>
    /// <param name="eventKey">Ключ события, по которому применён исход.</param>
    IReadOnlyList<NotificationDecision> ForNightCheck(NightOccupancyDecision change, Guid? questionId, string eventKey);

    /// <summary>
    /// Вопрос администратора владельцу (<see cref="AdminCorrectionOutcome.AskOwner"/>) со ссылкой на вопрос и сообщения
    /// об освобождении места: владельцу при <see cref="AdminCorrectionOutcome.Release"/> (в том числе после ответа
    /// «уберу») и каждому, чьё занятие снято, при <see cref="AdminCorrectionOutcome.ReleaseAll"/>. Ответ владельца
    /// («уберу» и <see cref="AdminCorrectionOutcome.OwnerDeclined"/>) получает задавший вопрос администратор
    /// (<see cref="AdminCorrectionDecision.AdminReplyRecipientId"/>), если он среди <paramref name="adminIds"/>:
    /// разжалованный и удалённый об ответе не узнают. Вопрос без идентификатора вопроса —
    /// <see cref="ArgumentException"/>.
    /// </summary>
    /// <param name="change">Фактически применённое решение о действии администратора или об ответе владельца.</param>
    /// <param name="questionId">Вопрос владельцу; обязателен для <see cref="AdminCorrectionOutcome.AskOwner"/>.</param>
    /// <param name="adminIds">Действующие администраторы; нужны только для ответа владельца.</param>
    /// <param name="eventKey">Ключ события, по которому применён исход.</param>
    IReadOnlyList<NotificationDecision> ForAdminCorrection(
        AdminCorrectionDecision change, Guid? questionId, IReadOnlySet<Guid> adminIds, string eventKey);

    /// <summary>
    /// Сообщение каждому администратору об открытии офлайн-конфликта и о его автоматическом разрешении; о ручном
    /// разрешении — каждому, кроме разрешившего (<see cref="OfflineActionDecision.ResolvedBy"/>). Остальные исходы
    /// уведомлений не дают. Организация в системе одна, поэтому получатели — все действующие администраторы.
    /// </summary>
    /// <param name="change">Фактически применённое решение об офлайн-действии или конфликте.</param>
    /// <param name="adminIds">Действующие администраторы.</param>
    /// <param name="eventKey">Ключ события, по которому применён исход.</param>
    IReadOnlyList<NotificationDecision> ForConflict(OfflineActionDecision change, IReadOnlySet<Guid> adminIds, string eventKey);
}
