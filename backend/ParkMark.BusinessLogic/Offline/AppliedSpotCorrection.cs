namespace ParkMark.BusinessLogic.Offline;

/// <summary>
/// Исправление места, которое администратор применил при разрешении конфликта; координация передаёт его, когда оно
/// подтверждено записью истории исправления. При разрешении без исправления передаётся <c>null</c>.
/// </summary>
public sealed class AppliedSpotCorrection
{
    /// <summary>Создаёт факт применённого исправления.</summary>
    /// <param name="parkingId">Парковка исправленного места.</param>
    /// <param name="spotId">Исправленное место.</param>
    /// <param name="correctionHistoryId">Запись истории об исправлении места.</param>
    /// <param name="reason">Причина исправления.</param>
    public AppliedSpotCorrection(Guid parkingId, Guid spotId, Guid correctionHistoryId, string reason)
    {
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(parkingId));
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
        if (correctionHistoryId == Guid.Empty)
            throw new ArgumentException("Нужна запись истории об исправлении.", nameof(correctionHistoryId));
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        ParkingId = parkingId;
        SpotId = spotId;
        CorrectionHistoryId = correctionHistoryId;
        Reason = reason;
    }

    /// <summary>Парковка исправленного места.</summary>
    public Guid ParkingId { get; }

    /// <summary>Исправленное место.</summary>
    public Guid SpotId { get; }

    /// <summary>Запись истории об исправлении места.</summary>
    public Guid CorrectionHistoryId { get; }

    /// <summary>Причина исправления.</summary>
    public string Reason { get; }
}
