using ParkMark.Coordination;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Mapping;

/// <summary>Карта и действия над местом: запросы → команды координации, представления → DTO.</summary>
internal static class ParkingMapping
{
    /// <summary>Карта глазами пользователя → ответ карты.</summary>
    public static ParkingMapResponse ToResponse(ParkingMapView map) => new()
    {
        ParkingId = map.ParkingId,
        Name = map.Name,
        ServerTime = map.ServerTime,
        AvailableForMe = map.AvailableForMe,
        Floors = map.Floors.Select(ToDto).ToArray(),
        My = new MyStateDto
        {
            Booking = map.My.Booking is { } booking ? BookingMapping.ToResponse(booking) : null,
            OccupiedSpot = map.My.OccupiedSpot is { } spot ? ToDto(spot) : null
        }
    };

    /// <summary>Отметка «Занял» или «Освободить» → команда координации.</summary>
    public static ManualActionCommand ToCommand(ManualActionRequest request) =>
        new(request.ClientEventId, request.DeviceCreatedAt);

    /// <summary>
    /// Результат отметки → ответ с местом и временем сервера. Код причины не передаётся: в контракте его нет, отказ
    /// ручной отметки приходит кодом ошибки.
    /// </summary>
    public static OccupancyResultResponse ToResponse(OccupancyResultView result) => new()
    {
        Result = ContractEnums.ToContract(result.Result),
        Spot = ToDto(result.Spot),
        ServerTime = result.ServerTime
    };

    /// <summary>Итог действия администратора над местом → место, ID записи истории и признак вопроса владельцу.</summary>
    public static AdminSpotActionResponse ToResponse(AdminSpotActionView action) => new()
    {
        Spot = ToDto(action.Spot),
        HistoryId = action.HistoryId,
        OwnerNotified = action.OwnerNotified
    };

    /// <summary>Итог «Освободить все» → число освобождённых мест.</summary>
    public static ReleaseAllResponse ToResponse(ReleaseAllView result) => new() { ReleasedCount = result.ReleasedCount };

    /// <summary>
    /// Место → место карты: свободное место со скрытым закреплением — <c>Booked</c> (ADR 0003); <c>occupant</c> и
    /// <c>heldBooking</c> заполнены, только если координация показала их администратору.
    /// </summary>
    public static SpotDto ToDto(SpotView spot) => new()
    {
        Id = spot.Id,
        Number = spot.Number,
        Status = spot.IsBooked ? SpotStatusDto.Booked : ContractEnums.ToContract(spot.Status),
        IsActive = spot.IsActive,
        Properties = spot.Properties.Select(property => new PropertyDto { Id = property.Id, Name = property.Name }).ToArray(),
        AvailableForMe = spot.AvailableForMe,
        IsMine = spot.IsMine,
        Occupant = spot.Occupant is { } occupant
            ? new OccupantDto
            {
                UserId = occupant.UserId,
                EmployeeId = occupant.EmployeeId,
                FullName = occupant.FullName,
                OccupiedAt = occupant.OccupiedAt
            }
            : null,
        HeldBooking = spot.HeldBooking is { } held
            ? new HeldBookingDto
            {
                BookingId = held.BookingId,
                UserId = held.UserId,
                EmployeeId = held.EmployeeId,
                FullName = held.FullName,
                CreatedAt = held.CreatedAt,
                DeadlineAt = held.DeadlineAt
            }
            : null
    };

    /// <summary>Ссылка на место → ссылка контракта со статусом места.</summary>
    public static SpotRefDto ToDto(SpotRefView spot) => new()
    {
        SpotId = spot.SpotId,
        Number = spot.Number,
        FloorId = spot.FloorId,
        FloorNumber = spot.FloorNumber,
        Status = ContractEnums.ToContract(spot.Status)
    };

    private static FloorDto ToDto(FloorView floor) => new()
    {
        Id = floor.Id,
        Number = floor.Number,
        Spots = floor.Spots.Select(ToDto).ToArray()
    };
}
