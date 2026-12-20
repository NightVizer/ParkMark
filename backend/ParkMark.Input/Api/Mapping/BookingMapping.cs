using ParkMark.Coordination.Bookings;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Mapping;

/// <summary>
/// Бронь: представления координации → DTO. Место скрытого закрепления в ответе брони — со статусом <c>Booked</c>, как на
/// карте (ADR 0003).
/// </summary>
internal static class BookingMapping
{
    /// <summary>Бронь → ответ брони.</summary>
    public static BookingResponse ToResponse(BookingView booking) => new()
    {
        Id = booking.Id,
        Status = ContractEnums.ToContract(booking.Status),
        CreatedAt = booking.CreatedAt,
        DeadlineAt = booking.DeadlineAt,
        ExtensionOffered = booking.ExtensionOffered,
        IsVirtual = booking.IsVirtual,
        AlternativeAddress = booking.AlternativeAddress,
        HeldSpot = booking.HeldSpot is { } heldSpot
            ? ParkingMapping.ToDto(heldSpot) with { Status = SpotStatusDto.Booked }
            : null
    };

    /// <summary>Назначение места при «Я приехал» → ответ с местом, этажом и временем назначения.</summary>
    public static ArrivalResponse ToResponse(ArrivalView arrival) => new()
    {
        BookingId = arrival.BookingId,
        Spot = ParkingMapping.ToDto(arrival.Spot),
        AssignedAt = arrival.AssignedAt
    };
}
