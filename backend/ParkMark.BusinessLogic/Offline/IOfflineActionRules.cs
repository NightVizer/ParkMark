using ParkMark.BusinessLogic.Access;
using ParkMark.BusinessLogic.Parking;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Offline;

/// <summary>
/// Внешний контракт офлайн-действий: первое получение «Занял» и «Освободить», сделанных без связи, перепроверка
/// открытого конфликта и его закрытие решением администратора. Повтор по <c>ClientEventId</c> правила не обрабатывают:
/// координация обнаруживает его до вызова и возвращает сохранённый <see cref="OccupancyEvent.SyncResult"/>.
/// Несогласованные факты (другой пользователь, место или парковка) дают <see cref="ArgumentException"/>.
/// </summary>
public interface IOfflineActionRules
{
    /// <summary>
    /// Проверяет новое офлайн-действие по актуальному месту теми же правилами, что и онлайн
    /// (<see cref="IManualSpotRules"/>). Без прав или без места — отказ; отказ правил места — конфликт; иначе действие
    /// принимается. Дата на устройстве первое получение не ограничивает.
    /// </summary>
    /// <param name="action">Офлайн-событие без записанного результата синхронизации.</param>
    /// <param name="actor">Факты о пользователе события на том же снимке.</param>
    /// <param name="current">Актуальные факты о месте события; <c>null</c>, если такого места нет.</param>
    /// <param name="permitted">Есть ли у пользователя права на действие сейчас.</param>
    OfflineActionDecision Receive(OccupancyEvent action, ActorState actor, SpotFacts? current, bool permitted);

    /// <summary>
    /// Перепроверяет открытый конфликт на актуальном снимке того же места и парковки. Конфликт остаётся открытым, если
    /// он другого парковочного дня, нет прав или места, действие сделано на устройстве раньше начала текущего занятия
    /// места, правила места действие не допускают или владелец занятия ещё не ответил на вопрос: место «под вопросом»
    /// либо актуален вопрос администратора о том же занятии. Иначе конфликт
    /// разрешается автоматически, и действие применяется. Закрытый конфликт и вопрос о другом месте — несогласованные
    /// факты.
    /// </summary>
    /// <param name="conflict">Открытый конфликт.</param>
    /// <param name="actor">Факты о пользователе события конфликта на том же снимке.</param>
    /// <param name="current">Актуальные факты о месте конфликта; <c>null</c>, если такого места нет.</param>
    /// <param name="openQuestion">
    /// Открытый вопрос владельцу занятия этого места (ночной или администратора), если координация его хранит;
    /// <c>null</c>, если вопроса нет.
    /// </param>
    /// <param name="permitted">Есть ли у пользователя права на действие сейчас.</param>
    /// <param name="today">Текущий парковочный день в часовом поясе парковки.</param>
    OfflineActionDecision Recheck(
        OfflineConflictFacts conflict,
        ActorState actor,
        SpotFacts? current,
        OccupancyQuestion? openQuestion,
        bool permitted,
        DateOnly today);

    /// <summary>
    /// Закрывает конфликт решением администратора с исправлением места или без него; решение помнит администратора
    /// (<see cref="OfflineActionDecision.ResolvedBy"/>). Закрытый конфликт — отказ «уже разрешён», пустая причина —
    /// отказ «нет причины». Исправление другого места или парковки и пустой идентификатор администратора —
    /// несогласованные факты.
    /// </summary>
    /// <param name="conflict">Разрешаемый конфликт.</param>
    /// <param name="adminId">Администратор, который закрывает конфликт.</param>
    /// <param name="correction">Применённое исправление места, подтверждённое записью истории; <c>null</c> — без исправления.</param>
    /// <param name="reason">Причина разрешения; обязательна.</param>
    OfflineActionDecision ResolveByAdmin(
        OfflineConflictFacts conflict,
        Guid adminId,
        AppliedSpotCorrection? correction,
        string? reason);
}
