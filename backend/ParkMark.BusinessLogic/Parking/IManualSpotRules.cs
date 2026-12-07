using ParkMark.BusinessLogic.Access;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Внешний контракт ручных действий с местом — «Занял» и «Освободить»; те же проверки применяет офлайн-синхронизация.
/// Координация применяет решение через <c>ParkingSpot.Occupy</c> / <c>ParkingSpot.Release</c> на том же снимке.
/// </summary>
public interface IManualSpotRules
{
    /// <summary>
    /// Проверяет ручное занятие. Отказ «активное состояние», если у сотрудника уже есть занятое место или действующая
    /// бронь, кроме брони, скрыто закреплённой за этим же местом; затем «недоступно», если место не входит во вместимость
    /// (занято, «под вопросом», закрыто или общее); затем «нет метки». Своё закрепление занимается как обычное место,
    /// чужое — вытесняется.
    /// </summary>
    SpotDecision EvaluateOccupy(ActorState actor, SpotFacts spot);

    /// <summary>
    /// Проверяет ручное освобождение: освободить может только занявший место пользователь, в том числе место
    /// «под вопросом»; иначе отказ «не тот владелец».
    /// </summary>
    SpotDecision EvaluateRelease(User user, SpotFacts spot);
}
