using ParkMark.Models;

namespace ParkMark.Coordination.Bookings;

/// <summary>
/// Бронь глазами её владельца. Скрытое закрепление наружу не выходит: видно только, виртуальная ли бронь.
/// </summary>
/// <param name="DeadlineAt">
/// Срок текущей стадии ожидания: срок первого часа, конец окна ответа или срок продления; <see langword="null"/>, если
/// бронь уже не ждёт прибытия.
/// </param>
/// <param name="ExtensionOffered">Брони предложено продление, и окно ответа открыто.</param>
/// <param name="IsVirtual">Бронь в виртуальной очереди: свободного незакреплённого места для неё нет.</param>
/// <param name="AlternativeAddress">Запасная парковка — только у виртуальной брони.</param>
public sealed record BookingView(
    Guid Id,
    BookingStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DeadlineAt,
    bool ExtensionOffered,
    bool IsVirtual,
    string? AlternativeAddress);

/// <summary>Назначение места при прибытии по брони.</summary>
/// <param name="BookingId">Бронь, по которой назначено место.</param>
/// <param name="Spot">Назначенное место с номером и этажом.</param>
/// <param name="AssignedAt">Когда место назначено: время первого «Я приехал».</param>
public sealed record ArrivalView(Guid BookingId, SpotRefView Spot, DateTimeOffset AssignedAt);
