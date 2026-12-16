using ParkMark.Coordination.Bookings;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Mapping;

/// <summary>Бронь: представления координации → DTO. Места до «Я приехал» нет ни в представлении, ни в ответе.</summary>
internal static class BookingMapping
{
    /// <summary>
    /// Бронь → ответ брони. Поле статуса в контракте пока строка: значение — имя перечисления контракта, как и
    /// после перевода поля в перечисление.
    /// </summary>
    public static BookingResponse ToResponse(BookingView booking) => new()
    {
        Id = booking.Id,
        Status = ContractEnums.ToContract(booking.Status).ToString(),
        CreatedAt = booking.CreatedAt,
        DeadlineAt = booking.DeadlineAt,
        ExtensionOffered = booking.ExtensionOffered,
        IsVirtual = booking.IsVirtual,
        AlternativeAddress = booking.AlternativeAddress
    };
}
