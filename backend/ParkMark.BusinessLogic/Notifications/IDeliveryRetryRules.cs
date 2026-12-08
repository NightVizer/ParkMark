using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Notifications;

/// <summary>
/// Внешний контракт повтора доставки. Потребитель — координация уведомлений после неудачной попытки Web Push. Всего
/// шесть попыток доставки: первая отправка и пять повторов через 5 с, 15 с, 30 с, 60 с и 3 мин; шестая неудача
/// завершает доставку статусом «не доставлено».
/// </summary>
public interface IDeliveryRetryRules
{
    /// <summary>
    /// Решает, когда повторить доставку или завершить её. Уведомление передаётся после атомарной регистрации одной
    /// неудачи (<see cref="Notification.RegisterFailedAttempt"/>); устаревшую попытку координация отсекает по ключу
    /// задания и номеру попытки. Завершённая доставка (уведомление не ожидает отправки) — без изменений. Ожидающее
    /// уведомление без зарегистрированной неудачи — <see cref="ArgumentException"/>.
    /// </summary>
    /// <param name="notification">Уведомление с уже учтённой неудачной попыткой.</param>
    /// <param name="failedAt">Момент неудачной попытки; от него отсчитывается срок повтора.</param>
    DeliveryRetryDecision OnDeliveryFailure(Notification notification, DateTimeOffset failedAt);
}
