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
