using ParkMark.Models;

namespace ParkMark.Coordination;

/// <summary>Ссылка на место: номер, этаж и статус на момент ответа.</summary>
public sealed record SpotRefView(Guid SpotId, string Number, Guid FloorId, string FloorNumber, SpotStatus Status);
