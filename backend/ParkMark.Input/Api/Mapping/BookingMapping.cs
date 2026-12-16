using ParkMark.Coordination.Bookings;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Mapping;

/// <summary>Бронь: представления координации → DTO. Места до «Я приехал» нет ни в представлении, ни в ответе.</summary>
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
        AlternativeAddress = booking.AlternativeAddress
    };

    /// <summary>Назначение места при «Я приехал» → ответ с местом, этажом и временем назначения.</summary>
    public static ArrivalResponse ToResponse(ArrivalView arrival) => new()
    {
        BookingId = arrival.BookingId,
        Spot = ParkingMapping.ToDto(arrival.Spot),
        AssignedAt = arrival.AssignedAt
    };
}
