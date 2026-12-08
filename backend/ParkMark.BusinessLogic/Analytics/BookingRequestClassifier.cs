using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Analytics;

/// <summary>Категория запроса брони для аналитики.</summary>
internal enum BookingRequestClass
{
    /// <summary>Событие не является запросом на создание брони или отказом «Мест нет»: например, отмена или истечение.</summary>
    None,

    /// <summary>Принятый запрос на создание брони, включая бронь в виртуальную очередь.</summary>
    Accepted,

    /// <summary>Отказ в создании брони по вместимости, включая лимиты, — «Мест нет».</summary>
    RefusedNoSpots
}

/// <summary>Единственное место, где задано соответствие записей истории категориям запросов брони.</summary>
internal sealed class BookingRequestClassifier
{
    /// <summary>
    /// Код отказа «Мест нет» в деталях истории брони; совпадает с кодом ошибки API <c>no_spots</c>
    /// (решение пользователя 2026-12-08).
    /// </summary>
    public const string NoSpotsRefusalCode = "no_spots";

    /// <summary>Относит запись истории к категории запроса брони по действию, исходу и коду отказа.</summary>
    public BookingRequestClass Classify(HistoryEntry entry) => entry switch
    {
        { ActionType: HistoryActionType.BookingCreated, Status: HistoryStatus.Succeeded } => BookingRequestClass.Accepted,
        { ActionType: HistoryActionType.BookingCreated, Status: HistoryStatus.Rejected }
            when entry.BookingDetails?.RefusalReasonCode == NoSpotsRefusalCode => BookingRequestClass.RefusedNoSpots,
        _ => BookingRequestClass.None
    };
}
