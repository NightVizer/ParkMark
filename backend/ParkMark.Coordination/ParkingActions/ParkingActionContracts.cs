using ParkMark.Coordination.Bookings;
using ParkMark.Models;

namespace ParkMark.Coordination.ParkingActions;

/// <summary>Отметка «Занял» или «Освободить» с устройства.</summary>
/// <param name="ClientEventId">Идентификатор отметки на устройстве; по нему повтор получает первый результат.</param>
/// <param name="DeviceCreatedAt">Когда отметку сделали на устройстве.</param>
public sealed record ManualActionCommand(Guid ClientEventId, DateTimeOffset DeviceCreatedAt);

/// <summary>Результат отметки «Занял» или «Освободить».</summary>
/// <param name="Result">Первый результат отметки; у новой онлайн-отметки — всегда принята.</param>
/// <param name="ReasonCode">Код причины первого результата, если он сохранён, например у отклонённой офлайн-отметки.</param>
/// <param name="Spot">Место после отметки.</param>
/// <param name="ServerTime">Время сервера — время сценария.</param>
public sealed record OccupancyResultView(
    SyncResult Result,
    string? ReasonCode,
    SpotRefView Spot,
    DateTimeOffset ServerTime);

/// <summary>Карта парковки глазами пользователя.</summary>
/// <param name="AvailableForMe">Личная вместимость N: сколько мест подходит пользователю сейчас.</param>
public sealed record ParkingMapView(
    Guid ParkingId,
    string Name,
    DateTimeOffset ServerTime,
    int AvailableForMe,
    IReadOnlyList<FloorView> Floors,
    MyStateView My);

/// <summary>Этаж карты с местами по номеру.</summary>
public sealed record FloorView(Guid Id, string Number, IReadOnlyList<SpotView> Spots);

/// <summary>
/// Место на карте. Свободное место со скрытым закреплением все видят забронированным (ADR 0003): <see cref="Status"/>
/// остаётся статусом модели, а <see cref="IsBooked"/> показывает бронь.
/// </summary>
/// <param name="IsActive">Открыто ли место; закрытое администратором — <see langword="false"/>.</param>
/// <param name="Properties">Метки места.</param>
/// <param name="AvailableForMe">Подходит ли место пользователю: свободно и допустимо по его меткам.</param>
/// <param name="IsMine">Место занимает сам пользователь.</param>
/// <param name="Occupant">Кто и с какого момента занимает место; видит только администратор.</param>
/// <param name="IsBooked">Свободное место держит за собой ожидающая бронь; видят все.</param>
/// <param name="HeldBooking">Чья бронь держит место; видит только администратор.</param>
public sealed record SpotView(
    Guid Id,
    string Number,
    SpotStatus Status,
    bool IsActive,
    IReadOnlyList<SpotPropertyView> Properties,
    bool AvailableForMe,
    bool IsMine,
    OccupantView? Occupant,
    bool IsBooked,
    HeldBookingView? HeldBooking);

/// <summary>Метка места.</summary>
/// <param name="Id">Постоянный GUID строки справочника меток места.</param>
/// <param name="Code">Имя значения <see cref="SpotTag"/>.</param>
/// <param name="Name">Подпись для людей.</param>
public sealed record SpotPropertyView(Guid Id, string Code, string Name);

/// <summary>Кто занимает место — только для администратора.</summary>
/// <param name="FullName">«Фамилия Имя Отчество»; отчества может не быть.</param>
public sealed record OccupantView(Guid UserId, string EmployeeId, string FullName, DateTimeOffset OccupiedAt);

/// <summary>Бронь, которая держит место, — только для администратора: по ней он отменяет бронь с карты.</summary>
/// <param name="FullName">«Фамилия Имя Отчество» владельца брони; отчества может не быть.</param>
/// <param name="DeadlineAt">Срок текущей стадии брони или <see langword="null"/>, если задания срока нет.</param>
public sealed record HeldBookingView(
    Guid BookingId,
    Guid UserId,
    string EmployeeId,
    string FullName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DeadlineAt);

/// <summary>Своё состояние пользователя на карте.</summary>
/// <param name="OccupiedSpot">Место, которое занимает пользователь, в том числе «под вопросом».</param>
/// <param name="Booking">Своя бронь, ожидающая прибытия, или <see langword="null"/>.</param>
public sealed record MyStateView(SpotRefView? OccupiedSpot, BookingView? Booking);

/// <summary>Итог действия администратора над местом.</summary>
/// <param name="Spot">Место после действия глазами администратора.</param>
/// <param name="HistoryId">Запись истории AdminCorrection; при повторе вопроса — запись прежнего вопроса.</param>
/// <param name="OwnerNotified">
/// Владелец занятия получил уведомление: вопрос администратора (в том числе прежний при повторе) или «Место
/// освобождено» при освобождении без вопроса. <see langword="false"/>, если владельца нет или действие его не уведомляет
/// (закрытие, открытие, назначение).
/// </param>
public sealed record AdminSpotActionView(SpotView Spot, Guid HistoryId, bool OwnerNotified);

/// <summary>Итог «Освободить все».</summary>
/// <param name="ReleasedCount">Сколько занятых мест освобождено.</param>
public sealed record ReleaseAllView(int ReleasedCount);
