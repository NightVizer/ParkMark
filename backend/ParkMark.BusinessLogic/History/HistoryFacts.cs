using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.History;

/// <summary>
/// Факты о событии, которое координация хочет записать в историю. Идентификатор записи координация задаёт
/// до сборки деталей, поэтому детали ссылаются на него. Парковка указывается для всех исходов, включая отказ без брони.
/// Конструктор проверяет только сами значения; согласованность деталей проверяет <see cref="IHistoryRecordRules"/>.
/// </summary>
public sealed class HistoryFacts
{
    /// <summary>Создаёт факты о событии истории.</summary>
    /// <param name="entryId">Идентификатор будущей записи истории.</param>
    /// <param name="parkingId">Парковка, к которой относится событие.</param>
    /// <param name="eventKey">Ключ события; различает, например, открытие и закрытие одного конфликта.</param>
    /// <param name="action">Действие.</param>
    /// <param name="status">Исход действия.</param>
    /// <param name="at">Момент события.</param>
    /// <param name="initiatorId">Пользователь, вызвавший событие; нет для событий системы.</param>
    /// <param name="detailKind">Вид переданных деталей.</param>
    /// <param name="booking">Детали брони.</param>
    /// <param name="occupancy">Детали офлайн-события или занятия.</param>
    /// <param name="admin">Детали действия администратора.</param>
    public HistoryFacts(
        Guid entryId,
        Guid parkingId,
        string eventKey,
        HistoryActionType action,
        HistoryStatus status,
        DateTimeOffset at,
        Guid? initiatorId,
        HistoryDetailKind detailKind,
        BookingHistoryDetails? booking = null,
        OccupancyEventHistoryDetails? occupancy = null,
        AdminActionHistoryDetails? admin = null)
    {
        if (entryId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор записи истории.", nameof(entryId));
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужна парковка события.", nameof(parkingId));
        ArgumentException.ThrowIfNullOrWhiteSpace(eventKey);
        if (initiatorId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор инициатора.", nameof(initiatorId));
        if (!Enum.IsDefined(action))
            throw new ArgumentOutOfRangeException(nameof(action));
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));
        if (!Enum.IsDefined(detailKind))
            throw new ArgumentOutOfRangeException(nameof(detailKind));

        EntryId = entryId;
        ParkingId = parkingId;
        EventKey = eventKey;
        Action = action;
        Status = status;
        At = at;
        InitiatorId = initiatorId;
        DetailKind = detailKind;
        Booking = booking;
        Occupancy = occupancy;
        Admin = admin;
    }

    /// <summary>Идентификатор будущей записи истории.</summary>
    public Guid EntryId { get; }

    /// <summary>Парковка, к которой относится событие.</summary>
    public Guid ParkingId { get; }

    /// <summary>Ключ события, по которому координация отсекает повтор.</summary>
    public string EventKey { get; }

    /// <summary>Действие.</summary>
    public HistoryActionType Action { get; }

    /// <summary>Исход действия.</summary>
    public HistoryStatus Status { get; }

    /// <summary>Момент события.</summary>
    public DateTimeOffset At { get; }

    /// <summary>Пользователь, вызвавший событие; нет для событий системы.</summary>
    public Guid? InitiatorId { get; }

    /// <summary>Вид переданных деталей.</summary>
    public HistoryDetailKind DetailKind { get; }

    /// <summary>Детали брони.</summary>
    public BookingHistoryDetails? Booking { get; }

    /// <summary>Детали офлайн-события или занятия.</summary>
    public OccupancyEventHistoryDetails? Occupancy { get; }

    /// <summary>Детали действия администратора.</summary>
    public AdminActionHistoryDetails? Admin { get; }
}
